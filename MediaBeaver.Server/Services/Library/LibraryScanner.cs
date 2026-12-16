namespace MediaBeaver.Server.Services.Library;

/// <param name="RelativePath">The file's path from the library folder, e.g. ACDC\Back In Black\Hells Bells.mp3.</param>
/// <param name="Folder">
/// The folder the file is in, from the library folder and starting with a separator, e.g. \ACDC\Back In Black.
/// Just \ for files directly in the library folder.
/// </param>
/// <param name="Name">The file name, e.g. Hells Bells.mp3.</param>
/// <param name="IsMusic">True when the file's extension is one of the music file extensions from Settings.</param>
public sealed record LibraryFile(string RelativePath, string Folder, string Name, bool IsMusic);

/// <param name="Path">The library folder, as a full path.</param>
/// <param name="Files">Sorted by folder, then by name, so each folder's files are together.</param>
/// <param name="Truncated">True when the library has more than <see cref="LibraryScanner.MaxFiles"/> files and only the first ones are listed.</param>
public sealed record LibraryListing(string Path, IReadOnlyList<LibraryFile> Files, bool Truncated);

/// <summary>Walks a library folder and lists every file in it and its subfolders.</summary>
public static class LibraryScanner
{
    /// <summary>A safety limit so a wrongly chosen folder (like C:\) can't produce an enormous reply.</summary>
    public const int MaxFiles = 50_000;

    private static readonly EnumerationOptions Options = new()
    {
        IgnoreInaccessible = true, // skip folders the server can't read rather than failing the whole scan
        AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
        RecurseSubdirectories = false, // we recurse ourselves, to skip dot folders without walking into them
    };

    private static readonly IComparer<string> NameOrder = StringComparer.CurrentCultureIgnoreCase;

    /// <summary>Lists the files under <paramref name="path"/>, sorted by folder and then name.</summary>
    /// <param name="musicExtensions">Extensions of music files (e.g. ".mp3"), used to set <see cref="LibraryFile.IsMusic"/>.</param>
    /// <param name="onlyMusicFiles">True to leave out files that aren't music.</param>
    /// <exception cref="ArgumentException">The path is blank or isn't a full path.</exception>
    /// <exception cref="DirectoryNotFoundException">The folder doesn't exist.</exception>
    /// <exception cref="UnauthorizedAccessException">The server isn't allowed to read the folder.</exception>
    public static LibraryListing Scan(
        string? path,
        IReadOnlySet<string>? musicExtensions = null,
        bool onlyMusicFiles = false,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Choose a library folder.");

        path = path.Trim();
        if (!System.IO.Path.IsPathFullyQualified(path))
            throw new ArgumentException("Enter a full path, for example D:\\Music.");

        var root = new DirectoryInfo(System.IO.Path.GetFullPath(path));
        if (!root.Exists) throw new DirectoryNotFoundException($"The folder {root.FullName} doesn't exist.");

        var files = new List<LibraryFile>();
        var pending = new Stack<DirectoryInfo>([root]);
        var truncated = false;

        while (pending.Count > 0 && !truncated)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var folder = pending.Pop();
            var relativeFolder = System.IO.Path.GetRelativePath(root.FullName, folder.FullName);
            var folderLabel = System.IO.Path.DirectorySeparatorChar + (relativeFolder == "." ? "" : relativeFolder);

            foreach (var file in folder.EnumerateFiles("*", Options))
            {
                var isMusic = musicExtensions?.Contains(file.Extension) ?? false;
                if (onlyMusicFiles && !isMusic) continue;
                if (files.Count == MaxFiles)
                {
                    truncated = true;
                    break;
                }
                files.Add(new LibraryFile(
                    System.IO.Path.GetRelativePath(root.FullName, file.FullName), folderLabel, file.Name, isMusic));
            }

            foreach (var subfolder in folder.EnumerateDirectories("*", Options))
            {
                if (!subfolder.Name.StartsWith('.')) pending.Push(subfolder); // .git, .config etc. are hidden by convention
            }
        }

        // By folder first, so a folder's own files stay together rather than being split by its subfolders
        files.Sort((a, b) =>
        {
            var byFolder = NameOrder.Compare(a.Folder, b.Folder);
            return byFolder != 0 ? byFolder : NameOrder.Compare(a.Name, b.Name);
        });
        return new LibraryListing(root.FullName, files, truncated);
    }
}
