using System.Text.RegularExpressions;

namespace MediaBeaver.Server.Services.Organise;

/// <summary>
/// Works out where a file goes in the new library from the single-disc or multi-disc file structure setting,
/// e.g. <c>{Band}\{Album}({Year})\{TrackNumber}{Title}</c> gives <c>AC_DC\Back in Black(1980)\01Hells Bells.mp3</c>.
/// </summary>
public static partial class NewLibraryPath
{
    /// <summary>Characters Windows doesn't allow in a file or folder name. Each is replaced with an underscore, as iTunes does (AC/DC gives AC_DC).</summary>
    private static readonly char[] InvalidNameChars = ['<', '>', ':', '"', '/', '\\', '|', '?', '*'];

    /// <summary>Names Windows keeps for devices; a folder or file can't be called these.</summary>
    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    /// <summary>
    /// The file's path in the new library, relative to the new library folder. Placeholders:
    /// {Band} (the album artist, or the artist), {Artist}, {Album}, {Year}, {TrackNumber} (two digits), {DiscNumber} and {Title}.
    /// Folders are separated by \ (or /), and the file keeps its original extension.
    /// </summary>
    /// <param name="originalName">The file's current name, used as the title if the LLM gave none.</param>
    public static string Build(string structure, TrackDetails track, string originalName)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Band"] = FirstNonBlank(track.AlbumArtist, track.Artist) ?? "Unknown Artist",
            ["Artist"] = FirstNonBlank(track.Artist, track.AlbumArtist) ?? "Unknown Artist",
            ["Album"] = FirstNonBlank(track.Album) ?? "Unknown Album",
            ["Year"] = TrackDetails.ParseYear(track.Year)?.ToString() ?? "",
            ["TrackNumber"] = TrackDetails.ParseTrackNumber(track.TrackNumber)?.ToString("00") ?? "",
            ["DiscNumber"] = TrackDetails.ParseTrackNumber(track.DiscNumber)?.ToString() ?? "",
            ["Title"] = FirstNonBlank(track.Title) ?? Path.GetFileNameWithoutExtension(originalName),
        };

        var segments = structure
            .Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries)
            .Select(segment => Placeholder().Replace(segment, m =>
                values.TryGetValue(m.Groups[1].Value, out var value) ? SafeName(value) : m.Value))
            .Select(Tidy)
            .ToList();
        if (segments.Count == 0) segments.Add(SafeName(values["Title"]));

        segments[^1] += Path.GetExtension(originalName);
        return Path.Combine([.. segments]);
    }

    private static string? FirstNonBlank(params string?[] values) =>
        values.Select(v => v?.Trim()).FirstOrDefault(v => !string.IsNullOrEmpty(v));

    /// <summary>A value made safe to put in a file or folder name.</summary>
    private static string SafeName(string value)
    {
        var chars = value.Select(c => char.IsControl(c) || InvalidNameChars.Contains(c) ? '_' : c).ToArray();
        return new string(chars);
    }

    /// <summary>
    /// Cleans up a folder or file name after the placeholders are filled in: drops brackets left empty
    /// by a missing value (e.g. "Album()" when there's no year), squeezes spaces, and trims the spaces
    /// and dots Windows doesn't allow at the end of a name.
    /// </summary>
    private static string Tidy(string name)
    {
        name = EmptyBrackets().Replace(name, "");
        name = Spaces().Replace(name, " ").Trim().TrimEnd('.', ' ');
        if (name.Length == 0 || name.All(c => c == '.')) return "Unknown";
        return ReservedNames.Contains(name) ? name + "_" : name;
    }

    [GeneratedRegex(@"\{(\w+)\}")]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"\(\s*\)|\[\s*\]")]
    private static partial Regex EmptyBrackets();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
