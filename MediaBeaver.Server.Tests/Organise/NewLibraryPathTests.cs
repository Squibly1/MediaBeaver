using MediaBeaver.Server.Services.Organise;
using MediaBeaver.Server.Services.Settings;

namespace MediaBeaver.Server.Tests.Organise;

public class NewLibraryPathTests
{
    private static TrackDetails Track(
        string title = "Hells Bells", string artist = "AC/DC", string album = "Back in Black",
        string albumArtist = "AC/DC", string trackNumber = "1", string year = "1980", string discNumber = "1") =>
        new("ACDC\\01 hells bells.mp3", title, artist, album, albumArtist, trackNumber, year, DiscNumber: discNumber);

    [Fact]
    public void Build_WithTheDefaultStructure_FillsEveryPlaceholder()
    {
        var path = NewLibraryPath.Build(FileSystemSettings.DefaultNewLibraryStructure, Track(), "01 hells bells.mp3");

        Assert.Equal(Path.Combine("AC_DC", "Back in Black (1980)", "01 Hells Bells.mp3"), path);
    }

    [Fact]
    public void Build_WithTheDefaultMultiDiscStructure_PutsEachDiscInItsOwnFolder()
    {
        var path = NewLibraryPath.Build(FileSystemSettings.DefaultMultiDiscLibraryStructure, Track(discNumber: "2"), "a.mp3");

        Assert.Equal(Path.Combine("AC_DC", "Back in Black (1980)", "Disk 2", "01 Hells Bells.mp3"), path);
    }

    [Theory]
    [InlineData("2", "Disc 2")]
    [InlineData("2/3", "Disc 2")]
    [InlineData("", "Disc")]
    public void Build_FillsTheDiscNumber(string discNumber, string expected)
    {
        var path = NewLibraryPath.Build(@"{Album}\Disc {DiscNumber}\{Title}", Track(discNumber: discNumber), "a.mp3");

        Assert.Equal(Path.Combine("Back in Black", expected, "Hells Bells.mp3"), path);
    }

    [Fact]
    public void Build_ReplacesCharactersWindowsDoesntAllow()
    {
        var path = NewLibraryPath.Build(@"{Band}\{Title}", Track(title: "What? Is: \"This\""), "a.mp3");

        Assert.Equal(Path.Combine("AC_DC", "What_ Is_ _This_.mp3"), path);
    }

    [Fact]
    public void Build_WithNoYear_DropsTheEmptyBrackets()
    {
        var path = NewLibraryPath.Build(@"{Album} ({Year})\{Title}", Track(year: ""), "a.flac");

        Assert.Equal(Path.Combine("Back in Black", "Hells Bells.flac"), path);
    }

    [Theory]
    [InlineData("1", "01")]
    [InlineData("07", "07")]
    [InlineData("3/12", "03")]
    [InlineData("12", "12")]
    public void Build_PadsTheTrackNumberToTwoDigits(string trackNumber, string expected)
    {
        var path = NewLibraryPath.Build("{TrackNumber} {Title}", Track(trackNumber: trackNumber), "a.mp3");

        Assert.Equal($"{expected} Hells Bells.mp3", path);
    }

    [Fact]
    public void Build_WithBlankDetails_UsesUnknownNamesAndTheOriginalFileName()
    {
        var path = NewLibraryPath.Build(@"{Band}\{Album}\{Title}", Track(title: "", artist: "", album: "", albumArtist: ""), "my song.ogg");

        Assert.Equal(Path.Combine("Unknown Artist", "Unknown Album", "my song.ogg"), path);
    }

    [Fact]
    public void Build_Band_IsTheAlbumArtistOrElseTheArtist()
    {
        Assert.Equal("Various.mp3", NewLibraryPath.Build("{Band}", Track(artist: "Abba", albumArtist: "Various"), "a.mp3"));
        Assert.Equal("Abba.mp3", NewLibraryPath.Build("{Band}", Track(artist: "Abba", albumArtist: ""), "a.mp3"));
    }

    [Fact]
    public void Build_CantClimbOutOfTheNewLibrary()
    {
        var path = NewLibraryPath.Build(@"{Band}\{Title}", Track(albumArtist: "..", title: "..\\..\\x"), "a.mp3");

        Assert.DoesNotContain("..\\", path);
        Assert.DoesNotContain("../", path);
        Assert.False(Path.IsPathRooted(path));
    }
}
