namespace MediaBeaver.Server.Services.Library;

/// <param name="RelativePath">The file's path from the folder, as the page sent it.</param>
/// <param name="Error">Why it couldn't be deleted; null if it was.</param>
public sealed record DeletedFile(string RelativePath, string? Error);

/// <summary>
/// Deletes files the Organise page ticked, from the library or the new library, and any folders that leaves
/// empty, up to (not including) the folder itself.
/// </summary>
public static class FolderFileDeleter
{
    /// <summary>One file failing doesn't stop the others.</summary>
    /// <param name="folderPath">The library or new library folder.</param>
    /// <param name="missingFolderMessage">What to say if the folder is blank or not a full path.</param>
    /// <param name="relativePaths">The files, as paths from the folder.</param>
    /// <exception cref="ArgumentException">The folder is missing or not a full path, or a file isn't inside it.</exception>
    public static async Task<IReadOnlyList<DeletedFile>> DeleteAsync(
        string? folderPath, string missingFolderMessage, IReadOnlyList<string> relativePaths,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(folderPath) || !Path.IsPathFullyQualified(folderPath))
            throw new ArgumentException(missingFolderMessage);
        var folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folderPath));
        if (relativePaths.Count == 0) throw new ArgumentException("Tick at least one file to delete.");
        if (relativePaths.Count > LibraryScanner.MaxFiles)
            throw new ArgumentException($"Delete at most {LibraryScanner.MaxFiles} files at a time.");

        // Check every path before deleting anything, so a bad request deletes nothing.
        var paths = relativePaths.Select(p => InsideFolder(folder, p)).ToList();

        // Deleting is disk work, so keep it off the request thread.
        return await Task.Run(() =>
        {
            var results = new List<DeletedFile>();
            var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < paths.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                results.Add(DeleteFile(relativePaths[i], paths[i]));
                folders.Add(Path.GetDirectoryName(paths[i])!);
            }
            // Deepest first, so a folder whose only content was an emptied folder goes too.
            foreach (var emptied in folders.OrderByDescending(f => f.Length)) RemoveEmptyFolders(emptied, folder);
            return results;
        }, cancellationToken);
    }

    private static DeletedFile DeleteFile(string relativePath, string path)
    {
        try
        {
            // Gone already counts as done: the page only wants it out of the folder.
            if (File.Exists(path)) File.Delete(path);
            return new DeletedFile(relativePath, null);
        }
        catch (UnauthorizedAccessException)
        {
            return new DeletedFile(relativePath, "The server isn't allowed to delete it.");
        }
        catch (IOException ex)
        {
            return new DeletedFile(relativePath, ex.Message);
        }
    }

    /// <summary>Removes the folder if it's empty, then its parent if that's now empty, stopping at <paramref name="root"/>.</summary>
    private static void RemoveEmptyFolders(string folder, string root)
    {
        try
        {
            while (folder.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                   && Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
            {
                Directory.Delete(folder);
                folder = Path.GetDirectoryName(folder)!;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // An empty folder left behind is harmless.
        }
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
