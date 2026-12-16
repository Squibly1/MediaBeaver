using MediaBeaver.Server.Services.Library;

namespace MediaBeaver.Server.Tests.Library;

public sealed class LibraryScannerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "mb-library-" + Guid.NewGuid().ToString("N"));

    public LibraryScannerTests()
    {
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        if (!Directory.Exists(_root)) return;
        foreach (var entry in Directory.EnumerateFileSystemEntries(_root, "*", SearchOption.AllDirectories))
            File.SetAttributes(entry, File.GetAttributes(entry) & ~(FileAttributes.Hidden | FileAttributes.ReadOnly));
        Directory.Delete(_root, recursive: true);
    }

    private void CreateFile(string relativePath)
    {
        var full = Path.Combine(_root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, "");
    }

    private static string P(params string[] parts) => Path.Combine(parts);

    [Fact]
    public void Scan_ListsFilesInAllSubfolders_SortedByFolderThenName()
    {
        CreateFile(P("ACDC", "Back In Black", "Shoot to Thrill.mp3"));
        CreateFile(P("ACDC", "Back In Black", "Hells Bells.mp3"));
        CreateFile(P("Abba", "Gold", "Waterloo.mp3"));
        CreateFile("loose.mp3");

        var listing = LibraryScanner.Scan(_root);

        Assert.Equal(
            ["loose.mp3", P("Abba", "Gold", "Waterloo.mp3"), P("ACDC", "Back In Black", "Hells Bells.mp3"),
             P("ACDC", "Back In Black", "Shoot to Thrill.mp3")],
            listing.Files.Select(f => f.RelativePath));
        Assert.Equal(_root, listing.Path);
        Assert.False(listing.Truncated);
    }

    [Fact]
    public void Scan_KeepsAFoldersOwnFilesTogether_AheadOfItsSubfolders()
    {
        CreateFile(P("Band", "a.mp3"));
        CreateFile(P("Band", "Live", "b.mp3"));
        CreateFile(P("Band", "z.mp3"));

        var listing = LibraryScanner.Scan(_root);

        Assert.Equal([P("Band", "a.mp3"), P("Band", "z.mp3"), P("Band", "Live", "b.mp3")],
            listing.Files.Select(f => f.RelativePath));
    }

    [Fact]
    public void Scan_GivesEachFilesFolderAndName()
    {
        CreateFile(P("ACDC", "Back In Black", "Hells Bells.mp3"));
        CreateFile("loose.mp3");

        var listing = LibraryScanner.Scan(_root);

        var sep = Path.DirectorySeparatorChar.ToString();
        Assert.Equal((sep, "loose.mp3"), (listing.Files[0].Folder, listing.Files[0].Name));
        Assert.Equal((sep + P("ACDC", "Back In Black"), "Hells Bells.mp3"), (listing.Files[1].Folder, listing.Files[1].Name));
    }

    [Fact]
    public void Scan_MarksMusicFiles_ByExtension()
    {
        CreateFile(P("Album", "song.MP3"));
        CreateFile(P("Album", "cover.jpg"));

        var listing = LibraryScanner.Scan(_root, new HashSet<string>([".mp3"], StringComparer.OrdinalIgnoreCase));

        Assert.Equal([("cover.jpg", false), ("song.MP3", true)], listing.Files.Select(f => (f.Name, f.IsMusic)));
    }

    [Fact]
    public void Scan_SkipsDotFolders()
    {
        CreateFile(P(".git", "config"));
        CreateFile(P("Band", "song.mp3"));

        var listing = LibraryScanner.Scan(_root);

        Assert.Equal([P("Band", "song.mp3")], listing.Files.Select(f => f.RelativePath));
    }

    [Fact]
    public void Scan_SkipsHiddenFilesAndFolders()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Hidden is a file attribute on Windows only.");
        CreateFile("visible.mp3");
        CreateFile("hidden.mp3");
        CreateFile(P("HiddenFolder", "inside.mp3"));
        File.SetAttributes(Path.Combine(_root, "hidden.mp3"), FileAttributes.Hidden);
        new DirectoryInfo(Path.Combine(_root, "HiddenFolder")).Attributes |= FileAttributes.Hidden;

        var listing = LibraryScanner.Scan(_root);

        Assert.Equal(["visible.mp3"], listing.Files.Select(f => f.RelativePath));
    }

    [Fact]
    public void Scan_EmptyFolder_ListsNothing()
    {
        Assert.Empty(LibraryScanner.Scan(_root).Files);
    }

    [Fact]
    public void Scan_MissingFolder_Throws()
    {
        Assert.Throws<DirectoryNotFoundException>(() => LibraryScanner.Scan(Path.Combine(_root, "nope")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("Music")]
    public void Scan_BlankOrRelativePath_Throws(string? path)
    {
        Assert.Throws<ArgumentException>(() => LibraryScanner.Scan(path));
    }

    [Fact]
    public void Scan_Cancelled_Throws()
    {
        CreateFile("song.mp3");

        Assert.Throws<OperationCanceledException>(
            () => LibraryScanner.Scan(_root, cancellationToken: new CancellationToken(canceled: true)));
    }

    [Fact]
    public void Scan_WithExtensions_ListsOnlyMatchingFiles_IgnoringCase()
    {
        CreateFile(P("Band", "song.mp3"));
        CreateFile(P("Band", "LOUD.FLAC"));
        CreateFile(P("Band", "cover.jpg"));
        CreateFile(P("Band", "notes.txt"));

        var listing = LibraryScanner.Scan(
            _root, new HashSet<string>([".mp3", ".flac"], StringComparer.OrdinalIgnoreCase), onlyMusicFiles: true);

        Assert.Equal([P("Band", "LOUD.FLAC"), P("Band", "song.mp3")], listing.Files.Select(f => f.RelativePath));
    }
}
