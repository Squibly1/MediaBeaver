using MediaBeaver.Server.Services.Settings;
using TagLib;

namespace MediaBeaver.Server.Services.Organise;

/// <summary>What happened to one file.</summary>
/// <param name="RelativePath">The file's path from the library folder, as the page sent it.</param>
/// <param name="NewRelativePath">Where it went, from the new library folder; null if it failed.</param>
/// <param name="Error">Why it failed; null if it worked.</param>
public sealed record OrganisedFile(string RelativePath, string? NewRelativePath, string? Error);

/// <param name="Copied">True if the files were copied (the originals kept); false if they were moved.</param>
public sealed record OrganiseResult(bool Copied, IReadOnlyList<OrganisedFile> Files);

/// <summary>
/// Puts identified files into the new library: each goes to the place the "New library structure"
/// setting gives it, copied or moved (the "Copy files" setting), with the identified details written
/// into its tags (after clearing the old ones, if "Delete existing metadata tags" is on).
/// </summary>
public sealed class LibraryOrganiser(ISettingsStore settingsStore)
{
    /// <summary>The page sends files in batches; more than this in one request is almost certainly a mistake.</summary>
    public const int MaxFilesPerRequest = 1000;

    /// <exception cref="ArgumentException">A folder is missing or not a full path, or a file isn't inside the library.</exception>
    public async Task<OrganiseResult> OrganiseAsync(
        string libraryPath, string newLibraryPath, IReadOnlyList<TrackDetails> tracks, CancellationToken cancellationToken = default)
    {
        var library = FullFolderPath(libraryPath, "Choose a library folder first.");
        var newLibrary = FullFolderPath(newLibraryPath, "Choose a new library folder first.");
        if (!Directory.Exists(library)) throw new ArgumentException("The library folder no longer exists.");
        if (tracks.Count == 0) throw new ArgumentException("Tick at least one identified track to organise.");
        if (tracks.Count > MaxFilesPerRequest) throw new ArgumentException($"Organise at most {MaxFilesPerRequest} files at a time.");

        // Check every path before touching any file, so a bad request changes nothing.
        var sources = tracks.Select(t => InsideFolder(library, t.RelativePath)).ToList();

        var settings = (await settingsStore.GetAsync(cancellationToken)).Settings.FileSystem;

        // Copying and tagging is slow disk work, so keep it off the request thread.
        return await Task.Run(() =>
        {
            Directory.CreateDirectory(newLibrary);
            var results = new List<OrganisedFile>();
            for (var i = 0; i < tracks.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                results.Add(OrganiseFile(tracks[i], sources[i], newLibrary, settings));
            }
            return new OrganiseResult(settings.CopyFiles, results);
        }, cancellationToken);
    }

    private static OrganisedFile OrganiseFile(TrackDetails track, string source, string newLibrary, FileSystemSettings settings)
    {
        string? newRelativePath = null;
        try
        {
            if (!System.IO.File.Exists(source))
                return Failed("It's no longer in the library folder.");

            newRelativePath = NewLibraryPath.Build(settings.LibraryStructureFor(track), track, Path.GetFileName(source));
            var destination = InsideFolder(newLibrary, newRelativePath);

            if (string.Equals(source, destination, StringComparison.OrdinalIgnoreCase))
            {
                // Already where it belongs: just update its tags.
                TrackTagWriter.Write(destination, track, settings.ClearMetadataTags);
                return new OrganisedFile(track.RelativePath, newRelativePath, null);
            }
            if (System.IO.File.Exists(destination))
                return Failed($"There's already a file at {newRelativePath}.");

            // Copy, then tag the copy, and only then remove the original (when moving). If anything
            // fails, the original is untouched and the half-made copy is removed.
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            System.IO.File.Copy(source, destination);
            try
            {
                TrackTagWriter.Write(destination, track, settings.ClearMetadataTags);
            }
            catch
            {
                System.IO.File.Delete(destination);
                throw;
            }
            if (!settings.CopyFiles) System.IO.File.Delete(source);

            return new OrganisedFile(track.RelativePath, newRelativePath, null);
        }
        catch (UnsupportedFormatException)
        {
            return Failed("Tags can't be written to this kind of file.");
        }
        catch (CorruptFileException)
        {
            return Failed("It doesn't look like a valid audio file, so its tags couldn't be written.");
        }
        catch (UnauthorizedAccessException)
        {
            return Failed("The server isn't allowed to read or write it.");
        }
        catch (Exception ex) when (ex is IOException or ArgumentException)
        {
            return Failed(ex.Message);
        }

        OrganisedFile Failed(string error) => new(track.RelativePath, newRelativePath, error);
    }

    private static string FullFolderPath(string? path, string missingMessage)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path)) throw new ArgumentException(missingMessage);
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    }

    /// <summary>The full path of a relative path inside a folder; throws if it leads outside it.</summary>
    private static string InsideFolder(string folder, string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath) || Path.IsPathRooted(relativePath))
            throw new ArgumentException($"'{relativePath}' isn't a path inside the folder.");
        var fullPath = Path.GetFullPath(Path.Combine(folder, relativePath));
        if (!fullPath.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException($"'{relativePath}' isn't a path inside the folder.");
        return fullPath;
    }
}
