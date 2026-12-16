using MediaBeaver.Server.Services.Settings;

namespace MediaBeaver.Server.Tests.Settings;

public sealed class FileSystemSettingsTests
{
    [Theory]
    [InlineData(".mp3, .flac")]
    [InlineData("mp3,flac")]
    [InlineData(" .MP3 ;  flac ")]
    [InlineData(".mp3 .flac")]
    public void ParseMusicFileExtensions_AcceptsCommonWaysOfWritingTheList(string list)
    {
        var extensions = new FileSystemSettings { MusicFileExtensions = list }.ParseMusicFileExtensions();

        Assert.Equal(2, extensions.Count);
        Assert.Contains(".mp3", extensions);
        Assert.Contains(".FLAC", extensions); // matching ignores case
    }

    [Fact]
    public void ParseMusicFileExtensions_DefaultList_IncludesTheCommonFormats()
    {
        var extensions = new FileSystemSettings().ParseMusicFileExtensions();

        Assert.Superset(new HashSet<string> { ".mp3", ".flac", ".m4a", ".ogg", ".wav" }, extensions.ToHashSet());
        Assert.DoesNotContain(".jpg", extensions);
    }
}
