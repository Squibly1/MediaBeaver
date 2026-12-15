using MediaBeaver.Server.Services.Folders;

namespace MediaBeaver.Server.Tests.Folders;

public sealed class FolderBrowserTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "mb-folders-" + Guid.NewGuid().ToString("N"));

    public FolderBrowserTests()
    {
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        if (!Directory.Exists(_root)) return;
        foreach (var dir in Directory.EnumerateDirectories(_root, "*", SearchOption.AllDirectories))
            File.SetAttributes(dir, FileAttributes.Directory); // clear Hidden so it can be deleted
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void List_ReturnsSubfoldersSortedByName_AndNotFiles()
    {
        Directory.CreateDirectory(Path.Combine(_root, "beta"));
        Directory.CreateDirectory(Path.Combine(_root, "Alpha"));
        File.WriteAllText(Path.Combine(_root, "song.mp3"), "");

        var listing = FolderBrowser.List(_root);

        Assert.Equal(["Alpha", "beta"], listing.Folders.Select(f => f.Name));
        Assert.All(listing.Folders, f => Assert.Equal(FolderKind.Folder, f.Kind));
        Assert.Equal(Path.Combine(_root, "Alpha"), listing.Folders[0].Path);
    }

    [Fact]
    public void List_GivesTheFolderAndItsParent()
    {
        var child = Directory.CreateDirectory(Path.Combine(_root, "child")).FullName;

        var listing = FolderBrowser.List(child + "  "); // stray spaces are ignored

        Assert.Equal(child, listing.Path);
        Assert.Equal(_root, listing.Parent);
    }

    [Fact]
    public void List_DriveRoot_HasNoParent()
    {
        var driveRoot = Path.GetPathRoot(_root)!;

        Assert.Null(FolderBrowser.List(driveRoot).Parent);
    }

    [Fact]
    public void List_SkipsHiddenFolders()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Hidden is a folder attribute on Windows only.");
        Directory.CreateDirectory(Path.Combine(_root, "visible"));
        var hidden = Directory.CreateDirectory(Path.Combine(_root, "hidden"));
        hidden.Attributes |= FileAttributes.Hidden;

        var listing = FolderBrowser.List(_root);

        Assert.Equal(["visible"], listing.Folders.Select(f => f.Name));
    }

    [Fact]
    public void List_SkipsDotFolders()
    {
        Directory.CreateDirectory(Path.Combine(_root, ".config"));
        Directory.CreateDirectory(Path.Combine(_root, "Albums"));

        var listing = FolderBrowser.List(_root);

        Assert.Equal(["Albums"], listing.Folders.Select(f => f.Name));
    }

    [Fact]
    public void List_MissingFolder_Throws()
    {
        Assert.Throws<DirectoryNotFoundException>(() => FolderBrowser.List(Path.Combine(_root, "nope")));
    }

    [Theory]
    [InlineData("Music")]
    [InlineData(@"relative\path")]
    public void List_RelativePath_Throws(string path)
    {
        var ex = Assert.Throws<ArgumentException>(() => FolderBrowser.List(path));
        Assert.StartsWith("Enter a full path", ex.Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void List_Blank_ReturnsTheTopLevel(string? path)
    {
        var listing = FolderBrowser.List(path);

        Assert.Null(listing.Path);
        Assert.Null(listing.Parent);
        Assert.Contains(listing.Folders, f => f.Kind == FolderKind.Drive);
        Assert.All(listing.Folders, f => Assert.True(Directory.Exists(f.Path), f.Path));
    }
}
