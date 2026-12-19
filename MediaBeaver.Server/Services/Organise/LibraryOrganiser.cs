using MediaBeaver.Server.Services.Library;
using MediaBeaver.Server.Services.Settings;
using TagLib;

namespace MediaBeaver.Server.Services.Organise;

/// <summary>What went wrong with a file that couldn't be organised.</summary>
public enum OrganiseErrorKind
{
    /// <summary>Its details couldn't be written into its tags (an unsupported or damaged file, say).</summary>
    Metadata,

    /// <summary>Another track in the same organise goes to the same place, so it was left out rather than replace it.</summary>
    Clash,

    /// <summary>Anything else: it's gone from the library, a file is in the way, it couldn't be copied, and so on.</summary>
    Other,
}

/// <summary>What happened to one file.</summary>
/// <param name="RelativePath">The file's path from the library folder, as the page sent it.</param>
/// <param name="NewRelativePath">Where it went, or would have gone, from the new library folder; null if that's unknown.</param>
/// <param name="Error">Why it failed; null if it worked.</param>
/// <param name="ErrorKind">What kind of failure it was; null if it worked.</param>
public sealed record OrganisedFile(string RelativePath, string? NewRelativePath, string? Error, OrganiseErrorKind? ErrorKind = null);

public sealed record OrganiseResult(IReadOnlyList<OrganisedFile> Files);

/// <param name="RelativePath">The file's path from the library folder, as the page sent it.</param>
/// <param name="NewRelativePath">Where organising would put it, from the new library folder.</param>
public sealed record PlannedFile(string RelativePath, string NewRelativePath);

/// <summary>
/// Puts identified files into the new library: each goes to the place the file structure settings
/// give it, copied (the originals are kept), with the identified details written into its
/// tags (after clearing the old ones, if "Delete existing metadata tags" is on). A file already at that
/// place is replaced only with the "Overwrite existing files" setting on. Also lists and deletes the new library's files.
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
        var replace = settings.OverwriteFiles;

        // Copying and tagging is slow disk work, so keep it off the request thread.
        return await Task.Run(() =>
        {
            Directory.CreateDirectory(newLibrary);
            var results = new List<OrganisedFile>();
            // Where each track has gone, so a second track bound for the same place doesn't replace the first, even
            // with overwrite on: overwrite is for files from before, not for one track replacing another.
            var claimed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < tracks.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var track = tracks[i];
                string newRelativePath;
                try
                {
                    newRelativePath = NewLibraryPath.Build(settings.LibraryStructureFor(track), track, Path.GetFileName(sources[i]));
                }
                catch (ArgumentException ex)
                {
                    results.Add(new OrganisedFile(track.RelativePath, null, ex.Message, OrganiseErrorKind.Other));
                    continue;
                }
                if (claimed.TryGetValue(newRelativePath, out var first))
                {
                    results.Add(new OrganisedFile(track.RelativePath, newRelativePath, ClashMessage(first, newRelativePath), OrganiseErrorKind.Clash));
                    continue;
                }
                var result = OrganiseFile(track, sources[i], newRelativePath, newLibrary, settings, replace);
                if (result.Error is null) claimed[newRelativePath] = track.RelativePath;
                results.Add(result);
            }
            return new OrganiseResult(results);
        }, cancellationToken);
    }

    /// <summary>Why a track was left out: an earlier one in the same organise went to the same place.</summary>
    public static string ClashMessage(string firstRelativePath, string newRelativePath) =>
        $"Identified as the same track as {firstRelativePath}, which has gone to {newRelativePath}.";

    private static OrganisedFile OrganiseFile(
        TrackDetails track, string source, string newRelativePath, string newLibrary, FileSystemSettings settings, bool overwrite)
    {
        // Failures while writing the tags are metadata errors; any before or after are other errors.
        var writingTags = false;
        try
        {
            if (!System.IO.File.Exists(source))
                return Failed("It's no longer in the library folder.");

            var destination = InsideFolder(newLibrary, newRelativePath);

            if (string.Equals(source, destination, StringComparison.OrdinalIgnoreCase))
            {
                // Already where it belongs: just update its tags.
                writingTags = true;
                TrackTagWriter.Write(destination, track, settings.ClearMetadataTags);
                return new OrganisedFile(track.RelativePath, newRelativePath, null);
            }
            if (!overwrite && System.IO.File.Exists(destination))
                return Failed($"There's already a file at {newRelativePath}. Turn on \"Overwrite existing files\" in Settings to replace it.");

            // Copy to a temporary file beside the destination and tag that, then put it in place (replacing any
            // file already there). If anything fails, the original and any file already at the destination are
            // untouched, and the temporary copy is removed.
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            var temporary = TemporaryPathFor(destination);
            try
            {
                System.IO.File.Copy(source, temporary);
                writingTags = true;
                TrackTagWriter.Write(temporary, track, settings.ClearMetadataTags);
                writingTags = false;
                System.IO.File.Move(temporary, destination, overwrite);
            }
            catch
            {
                System.IO.File.Delete(temporary);
                throw;
            }

            return new OrganisedFile(track.RelativePath, newRelativePath, null);
        }
        catch (UnsupportedFormatException)
        {
            return Failed("Tags can't be written to this kind of file.", OrganiseErrorKind.Metadata);
        }
        catch (CorruptFileException)
        {
            return Failed("It doesn't look like a valid audio file, so its tags couldn't be written.", OrganiseErrorKind.Metadata);
        }
        catch (UnauthorizedAccessException)
        {
            return writingTags
                ? Failed("The server isn't allowed to write its tags.", OrganiseErrorKind.Metadata)
                : Failed("The server isn't allowed to read or write it.");
        }
        catch (Exception ex) when (ex is IOException or ArgumentException)
        {
            return Failed(ex.Message, writingTags ? OrganiseErrorKind.Metadata : OrganiseErrorKind.Other);
        }

        OrganisedFile Failed(string error, OrganiseErrorKind kind = OrganiseErrorKind.Other) =>
            new(track.RelativePath, newRelativePath, error, kind);
    }

    /// <summary>
    /// Where each track would go in the new library if it were organised now, following the file structure
    /// settings, without touching any file. The page uses it to tell which tracks are already in the new library.
    /// </summary>
    public async Task<IReadOnlyList<PlannedFile>> PlanAsync(IReadOnlyList<TrackDetails> tracks, CancellationToken cancellationToken = default)
    {
        if (tracks.Count > LibraryScanner.MaxFiles) throw new ArgumentException($"Plan at most {LibraryScanner.MaxFiles} files at a time.");
        var settings = (await settingsStore.GetAsync(cancellationToken)).Settings.FileSystem;
        return [.. tracks.Select(track => new PlannedFile(
            track.RelativePath,
            NewLibraryPath.Build(settings.LibraryStructureFor(track), track, Path.GetFileName(track.RelativePath))))];
    }

    /// <summary>
    /// A hidden file name beside the destination for the copy being tagged, keeping the extension, as that's how
    /// TagLib tells what kind of file it is: 01 Hells Bells.mp3 gives .01 Hells Bells.4f2a….mediabeaver.mp3.
    /// </summary>
    private static string TemporaryPathFor(string destination) =>
        Path.Combine(Path.GetDirectoryName(destination)!,
            $".{Path.GetFileNameWithoutExtension(destination)}.{Guid.NewGuid():N}{TemporaryMarker}{Path.GetExtension(destination)}");

    private const string TemporaryMarker = ".mediabeaver";

    /// <summary>The files in the new library, as the Organise page lists them. An empty list if the folder doesn't exist yet.</summary>
    /// <exception cref="ArgumentException">The folder is missing or isn't a full path.</exception>
    public async Task<LibraryListing> ListAsync(string newLibraryPath, CancellationToken cancellationToken = default)
    {
        var newLibrary = FullFolderPath(newLibraryPath, "Choose a new library folder first.");
        if (!Directory.Exists(newLibrary)) return new LibraryListing(newLibrary, [], false);

        var fileSystem = (await settingsStore.GetAsync(cancellationToken)).Settings.FileSystem;
        // Walking a big library is slow disk work, so keep it off the request thread.
        var listing = await Task.Run(
            () => LibraryScanner.Scan(newLibrary, fileSystem.ParseMusicFileExtensions(), fileSystem.OnlyShowMusicFiles, cancellationToken),
            cancellationToken);
        // Copies still being tagged aren't part of the library yet.
        return listing with { Files = [.. listing.Files.Where(f => !IsTemporary(f.Name))] };
    }

    private static bool IsTemporary(string fileName) =>
        fileName.StartsWith('.') && fileName.Contains(TemporaryMarker, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Deletes files from the new library, and any folders left empty, up to (not including) the new library folder.
    /// One file failing doesn't stop the others.
    /// </summary>
    /// <exception cref="ArgumentException">The folder is missing or not a full path, or a file isn't inside it.</exception>
    public Task<IReadOnlyList<DeletedFile>> DeleteAsync(
        string newLibraryPath, IReadOnlyList<string> relativePaths, CancellationToken cancellationToken = default)
        => FolderFileDeleter.DeleteAsync(newLibraryPath, "Choose a new library folder first.", relativePaths, cancellationToken);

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
