namespace MediaBeaver.Server.Data.Entities;

/// <summary>
/// What the LLM identified for one file, remembered so the file isn't sent to the LLM again.
/// Keyed by the file's path from the library folder (e.g. ACDC\Back In Black\Hells Bells.mp3), which is
/// all the LLM was sent, so the same path gets the same answer whichever library folder it's in.
/// </summary>
public sealed class IdentifiedTrackRecord
{
    /// <summary>The path from the library folder, with \ between folders. Compared ignoring case.</summary>
    public required string RelativePath { get; set; }

    public string Title { get; set; } = "";
    public string Artist { get; set; } = "";
    public string Album { get; set; } = "";
    public string AlbumArtist { get; set; } = "";
    public string TrackNumber { get; set; } = "";
    public string TrackTotal { get; set; } = "";
    public string DiscNumber { get; set; } = "";
    public string DiscTotal { get; set; } = "";
    public string Year { get; set; } = "";
    public string Genre { get; set; } = "";
    public bool Compilation { get; set; }
    public double Confidence { get; set; }

    /// <summary>The model that identified the file.</summary>
    public string Model { get; set; } = "";

    public DateTimeOffset IdentifiedAt { get; set; }
}
