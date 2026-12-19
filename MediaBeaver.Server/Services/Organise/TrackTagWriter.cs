using TagLib;

namespace MediaBeaver.Server.Services.Organise;

/// <summary>Writes the identified details into a music file's metadata tags, using TagLib#.</summary>
public static class TrackTagWriter
{
    static TrackTagWriter()
    {
        // Write ID3v2.4 tags. In the older v2.3, "/" separates several artists, so "AC/DC" reads
        // back as two artists, "AC" and "DC". Existing v2.3 tags are upgraded when the file is saved.
        TagLib.Id3v2.Tag.DefaultVersion = 4;
        TagLib.Id3v2.Tag.ForceDefaultVersion = true;
    }

    /// <summary>
    /// Writes the title, artists, album, track and disc numbers (with totals), year, genre and
    /// compilation flag into the file.
    /// </summary>
    /// <param name="clearExisting">
    /// True to remove every tag already in the file first (genre, comments, cover art and all),
    /// so only the identified details remain. False to keep the other tags and replace just these
    /// fields; a field the LLM left blank keeps its old value. The compilation flag is always set
    /// to what the LLM said, as it can't be left blank.
    /// </param>
    /// <exception cref="UnsupportedFormatException">TagLib# can't write tags in this kind of file.</exception>
    /// <exception cref="CorruptFileException">The file isn't a valid audio file of its kind.</exception>
    public static void Write(string path, TrackDetails track, bool clearExisting)
    {
        using var file = Open(path);

        if (clearExisting) file.RemoveTags(TagTypes.AllTags);
        // Make sure the file has the tag its players read, even if it had none (or they were just removed).
        foreach (var type in StandardTagTypes(file)) file.GetTag(type, create: true);

        var tag = file.Tag;
        if (Value(track.Title) is { } title) tag.Title = title;
        if (Value(track.Artist) is { } artist) tag.Performers = [artist];
        if (Value(track.AlbumArtist) is { } albumArtist) tag.AlbumArtists = [albumArtist];
        if (Value(track.Album) is { } album) tag.Album = album;
        if (TrackDetails.ParseTrackNumber(track.TrackNumber) is { } number) tag.Track = number;
        if (TrackDetails.ParseTrackNumber(track.TrackTotal) is { } trackTotal) tag.TrackCount = trackTotal;
        if (TrackDetails.ParseTrackNumber(track.DiscNumber) is { } disc) tag.Disc = disc;
        if (TrackDetails.ParseTrackNumber(track.DiscTotal) is { } discTotal) tag.DiscCount = discTotal;
        if (TrackDetails.ParseYear(track.Year) is { } year) tag.Year = year;
        if (Value(track.Genre) is { } genre) tag.Genres = [genre];
        SetCompilation(file, track.Compilation);

        file.Save();
    }

    /// <summary>
    /// Opens the file with TagLib#. An MP3 whose audio it can't find (behind a broken tag or junk, which players
    /// skip) is cut down to start at its audio and opened again; that drops the tags before the audio too.
    /// </summary>
    private static TagLib.File Open(string path)
    {
        try
        {
            return TagLib.File.Create(path);
        }
        catch (CorruptFileException) when (
            string.Equals(Path.GetExtension(path), ".mp3", StringComparison.OrdinalIgnoreCase) && Mp3Repair.TrimToFirstFrame(path))
        {
            return TagLib.File.Create(path);
        }
    }

    /// <summary>
    /// Sets or clears the compilation flag (iTunes' "part of a compilation"), which players use to keep a
    /// "Various Artists" album together. TagLib# has no common property for it, so each kind of tag is set itself.
    /// </summary>
    private static void SetCompilation(TagLib.File file, bool compilation)
    {
        foreach (var type in StandardTagTypes(file))
        {
            switch (file.GetTag(type))
            {
                case TagLib.Id3v2.Tag id3: id3.IsCompilation = compilation; break;
                case TagLib.Ogg.XiphComment xiph: xiph.IsCompilation = compilation; break;
                case TagLib.Mpeg4.AppleTag apple: apple.IsCompilation = compilation; break;
                case TagLib.Ape.Tag ape: ape.SetValue("Compilation", compilation ? "1" : null); break;
            }
        }
    }

    private static string? Value(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>The tag types that players expect in each kind of file.</summary>
    private static TagTypes[] StandardTagTypes(TagLib.File file) => file switch
    {
        TagLib.Mpeg.AudioFile => [TagTypes.Id3v2],
        TagLib.Flac.File => [TagTypes.Xiph],
        TagLib.Ogg.File => [TagTypes.Xiph],
        TagLib.Mpeg4.File => [TagTypes.Apple],
        TagLib.Asf.File => [TagTypes.Asf],
        // WAV: Windows reads RIFF INFO; most music players read ID3v2.
        TagLib.Riff.File => [TagTypes.RiffInfo, TagTypes.Id3v2],
        TagLib.Aiff.File => [TagTypes.Id3v2],
        TagLib.Ape.File or TagLib.WavPack.File => [TagTypes.Ape],
        _ => [],
    };
}
