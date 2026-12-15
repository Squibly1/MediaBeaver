namespace MediaBeaver.Server.Services.Folders;

public enum FolderKind
{
    /// <summary>A drive, such as C:\.</summary>
    Drive,
    /// <summary>A well-known folder, such as Music or Desktop.</summary>
    Place,
    Folder,
}

public sealed record FolderEntry(string Name, string Path, FolderKind Kind);

/// <param name="Path">The folder listed, or null for the top level (drives and well-known folders).</param>
/// <param name="Parent">The folder above, or null when going up leads to the top level.</param>
public sealed record FolderListing(string? Path, string? Parent, IReadOnlyList<FolderEntry> Folders);

/// <summary>
/// Lists folders on the server's file system, for the folder picker on the Discover page. A browser
/// can't see real paths on the server, so the page browses through this instead.
/// </summary>
public static class FolderBrowser
{
    private static readonly EnumerationOptions SubfolderOptions = new()
    {
        IgnoreInaccessible = true, // skip folders the server can't read rather than failing the whole listing
        AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
        RecurseSubdirectories = false,
    };

    /// <summary>Lists the subfolders of <paramref name="path"/>, or the top level when it's blank.</summary>
    /// <exception cref="ArgumentException">The path isn't a full path (e.g. "Music" rather than "D:\Music").</exception>
    /// <exception cref="DirectoryNotFoundException">The folder doesn't exist.</exception>
    /// <exception cref="UnauthorizedAccessException">The server isn't allowed to read the folder.</exception>
    public static FolderListing List(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return TopLevel();

        path = path.Trim();
        if (!System.IO.Path.IsPathFullyQualified(path))
            throw new ArgumentException($"Enter a full path, for example {ExamplePath}.");

        var folder = new DirectoryInfo(System.IO.Path.GetFullPath(path));
        if (!folder.Exists) throw new DirectoryNotFoundException($"The folder {folder.FullName} doesn't exist.");

        var subfolders = folder.EnumerateDirectories("*", SubfolderOptions)
            .Where(d => !d.Name.StartsWith('.')) // dot folders (.git, .config) are hidden by convention
            .OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(d => new FolderEntry(d.Name, d.FullName, FolderKind.Folder))
            .ToList();

        return new FolderListing(folder.FullName, folder.Parent?.FullName, subfolders);
    }

    private static string ExamplePath => OperatingSystem.IsWindows() ? @"D:\Music" : "/home/me/Music";

    /// <summary>Well-known folders first, then the drives (on Windows) or the root folder.</summary>
    private static FolderListing TopLevel()
    {
        var places = new (string Name, Environment.SpecialFolder Folder)[]
        {
            ("Music", Environment.SpecialFolder.MyMusic),
            ("Desktop", Environment.SpecialFolder.DesktopDirectory),
            ("Documents", Environment.SpecialFolder.MyDocuments),
            ("Home", Environment.SpecialFolder.UserProfile),
        }
            .Select(p => (p.Name, Path: Environment.GetFolderPath(p.Folder)))
            .Where(p => p.Path != "" && Directory.Exists(p.Path))
            .DistinctBy(p => p.Path, StringComparer.OrdinalIgnoreCase)
            .Select(p => new FolderEntry(p.Name, p.Path, FolderKind.Place));

        var drives = OperatingSystem.IsWindows()
            ? DriveInfo.GetDrives().Where(d => d.IsReady).Select(d => new FolderEntry(DriveName(d), d.RootDirectory.FullName, FolderKind.Drive))
            : [new FolderEntry("/", "/", FolderKind.Drive)];

        return new FolderListing(Path: null, Parent: null, [.. places, .. drives]);
    }

    /// <summary>"Data (D:)" style, like File Explorer, or just "D:" when the drive has no label.</summary>
    private static string DriveName(DriveInfo drive)
    {
        var letter = drive.Name.TrimEnd('\\');
        try
        {
            return string.IsNullOrWhiteSpace(drive.VolumeLabel) ? letter : $"{drive.VolumeLabel} ({letter})";
        }
        catch (IOException)
        {
            return letter;
        }
        catch (UnauthorizedAccessException)
        {
            return letter;
        }
    }
}
