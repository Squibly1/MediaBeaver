using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

namespace MediaBeaver.Server.Services.Organise;

/// <summary>A file to organise, with what the LLM identified about it (as the Organise page shows it).</summary>
/// <param name="RelativePath">The file's path from the library folder.</param>
/// <param name="TrackNumber">As the LLM gave it, e.g. "1", "01" or "1/12".</param>
/// <param name="Year">A year or a full date, e.g. "1980" or "1980-07-25".</param>
/// <param name="Compilation">True if the album is a compilation of different artists.</param>
/// <remarks>TrackTotal onwards can be left out of a request; blanks (and false) are fine.</remarks>
public sealed partial record TrackDetails(
    [Required] string RelativePath,
    string Title,
    string Artist,
    string Album,
    string AlbumArtist,
    string TrackNumber,
    string Year,
    string TrackTotal = "",
    string DiscNumber = "",
    string DiscTotal = "",
    string Genre = "",
    bool Compilation = false)
{
    /// <summary>A track or disc number, or a total ("01" and "1/12" both give 1), or null if there isn't one.</summary>
    public static uint? ParseTrackNumber(string? value) =>
        LeadingNumber().Match(value ?? "") is { Success: true } m && uint.TryParse(m.Value, out var n) && n > 0 ? n : null;

    /// <summary>The year from a year or a date ("1980-07-25" gives 1980), or null if there isn't one.</summary>
    public static uint? ParseYear(string? value) =>
        FourDigits().Match(value ?? "") is { Success: true } m ? uint.Parse(m.Value) : null;

    [GeneratedRegex(@"^\s*\d+")]
    private static partial Regex LeadingNumber();

    [GeneratedRegex(@"\d{4}")]
    private static partial Regex FourDigits();
}
