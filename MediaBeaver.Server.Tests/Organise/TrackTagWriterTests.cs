using MediaBeaver.Server.Services.Organise;

namespace MediaBeaver.Server.Tests.Organise;

/// <summary>
/// Writes tags into real (tiny) audio files. Each test file starts with the tags
/// title "Old Title", artist "Old Artist", album "Old Album", genre "Old Genre" and comment "Old comment".
/// </summary>
public sealed class TrackTagWriterTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("mediabeaver-tags-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    public static TheoryData<string> Formats => ["mp3", "flac", "m4a", "ogg", "wav"];

    private static readonly TrackDetails Identified =
        new("song", "Hells Bells", "AC/DC", "Back in Black", "AC/DC", "01", "1980-07-25",
            TrackTotal: "10", DiscNumber: "1", DiscTotal: "2", Genre: "Hard Rock", Compilation: true);

    private string CopyTestFile(string extension)
    {
        var path = Path.Combine(_folder, "song." + extension);
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Organise", "TestAudio", "song." + extension), path);
        return path;
    }

    [Theory]
    [MemberData(nameof(Formats))]
    public void Write_ClearingExistingTags_LeavesOnlyTheIdentifiedDetails(string format)
    {
        var path = CopyTestFile(format);

        TrackTagWriter.Write(path, Identified, clearExisting: true);

        using var file = TagLib.File.Create(path);
        Assert.Equal("Hells Bells", file.Tag.Title);
        Assert.Equal(["AC/DC"], file.Tag.Performers);
        Assert.Equal(["AC/DC"], file.Tag.AlbumArtists);
        Assert.Equal("Back in Black", file.Tag.Album);
        Assert.Equal(1u, file.Tag.Track);
        Assert.Equal(1980u, file.Tag.Year);
        Assert.Equal(10u, file.Tag.TrackCount);
        Assert.Equal(1u, file.Tag.Disc);
        Assert.Equal(2u, file.Tag.DiscCount);
        Assert.Equal(["Hard Rock"], file.Tag.Genres);
        Assert.True(string.IsNullOrEmpty(file.Tag.Comment), $"Comment was '{file.Tag.Comment}'");
    }

    [Theory]
    [MemberData(nameof(Formats))]
    public void Write_KeepingExistingTags_ReplacesOnlyTheIdentifiedFields(string format)
    {
        var path = CopyTestFile(format);
        string? oldComment;
        using (var before = TagLib.File.Create(path)) oldComment = before.Tag.Comment;

        TrackTagWriter.Write(path, Identified, clearExisting: false);

        using var file = TagLib.File.Create(path);
        Assert.Equal("Hells Bells", file.Tag.Title);
        Assert.Equal(["AC/DC"], file.Tag.Performers);
        Assert.Equal("Back in Black", file.Tag.Album);
        Assert.Equal(["Hard Rock"], file.Tag.Genres);
        Assert.Equal(1u, file.Tag.Disc);
        Assert.Equal(oldComment, file.Tag.Comment);
    }

    [Fact]
    public void Write_KeepingExistingTags_LeavesFieldsTheLlmLeftBlank()
    {
        var path = CopyTestFile("mp3");

        TrackTagWriter.Write(path, Identified with { Album = "", Artist = " ", Genre = "" }, clearExisting: false);

        using var file = TagLib.File.Create(path);
        Assert.Equal("Old Album", file.Tag.Album);
        Assert.Equal(["Old Artist"], file.Tag.Performers);
        Assert.Equal(["Old Genre"], file.Tag.Genres);
    }

    [Theory]
    [MemberData(nameof(Formats))]
    public void Write_SetsAndClearsTheCompilationFlag(string format)
    {
        var path = CopyTestFile(format);

        TrackTagWriter.Write(path, Identified with { Compilation = true }, clearExisting: false);
        Assert.True(IsCompilation(path));

        TrackTagWriter.Write(path, Identified with { Compilation = false }, clearExisting: false);
        Assert.False(IsCompilation(path));
    }

    /// <summary>Reads the compilation flag from the tag players read for the format (ID3v2 in a WAV).</summary>
    private static bool IsCompilation(string path)
    {
        using var file = TagLib.File.Create(path);
        return file switch
        {
            TagLib.Flac.File or TagLib.Ogg.File => ((TagLib.Ogg.XiphComment)file.GetTag(TagLib.TagTypes.Xiph)).IsCompilation,
            TagLib.Mpeg4.File => ((TagLib.Mpeg4.AppleTag)file.GetTag(TagLib.TagTypes.Apple)).IsCompilation,
            _ => ((TagLib.Id3v2.Tag)file.GetTag(TagLib.TagTypes.Id3v2)).IsCompilation,
        };
    }

    [Fact]
    public void Write_ToAFileThatIsntAudio_Throws()
    {
        var path = Path.Combine(_folder, "fake.mp3");
        File.WriteAllText(path, "not really an mp3");

        Assert.ThrowsAny<Exception>(() => TrackTagWriter.Write(path, Identified, clearExisting: true));
    }
}
