using System.ComponentModel.DataAnnotations;
using MediaBeaver.Server.Services.Llm;

namespace MediaBeaver.Server.Services.Settings;

/// <summary>
/// Settings the user edits on the Settings page. The API key is not part of this record:
/// it is stored separately, encrypted, and never sent back to the browser.
/// </summary>
public sealed record UserSettings
{
    [Required] public ConnectionSettings Connection { get; init; } = new();
    [Required] public PromptSettings Prompt { get; init; } = new();
    [Required] public FileSystemSettings FileSystem { get; init; } = new();
}

/// <summary>Which LLM to call and how.</summary>
public sealed record ConnectionSettings
{
    public const string DefaultModel = "claude-haiku-5-5";

    [Required, StringLength(100)]
    public string Model { get; init; } = DefaultModel;

    public LlmReasoningEffort Effort { get; init; } = LlmReasoningEffort.Medium;

    /// <summary>How many times a failed request (rate limit, server error, network) is retried.</summary>
    [Range(0, 10)]
    public int MaxRetries { get; init; } = 2;
}

/// <summary>How files are described to the LLM.</summary>
public sealed record PromptSettings
{
    /// <summary>Placeholder in the user prompt that is replaced with the file paths being identified.</summary>
    public const string FilePathsPlaceholder = "{FilePaths}";

    public const string DefaultSystemPrompt =
        """
        You identify music tracks from file paths. For each path, work out the most likely
        song and release, and say how sure you are.

        How to read a path:
        - The file name usually holds the title and/or artist. Folder names may hint at the
          album, disc, band, or nothing useful (e.g. "favourites").
        - Ignore formatting noise (underscores, "_-_", file extensions).
        - Correct obvious misspellings, but treat them as a reason for lower confidence.
        - Words like "remastered", "live", "demo", "radio edit" may indicate a specific release.
        - Paths that share a folder, or that clearly belong together, are likely related
          (same album or artist). Use this to identify the release.
        - To choose the release, use evidence in this order: words in the path that might indicate a specific release,
          the path itself and then related paths in the same batch, then default to the original studio album.

        Filling the fields:
        - Fill every field with your best guess, unless a field below says it can be empty.
          A human will review the results, so a plausible guess is more useful than a blank.
        - Return exactly one entry per input path and copy the path unchanged
          into "File path". If a path seems to name more than one song, pick the most
          likely interpretation and lower the confidence.
        - "Disc number": the disc the track is on, from the path (e.g. "CD2", "Disc 2", "2-05") or
          the release; "1" for a single-disc release.
        - "Track total" and "Disc total": how many tracks are on the disc, and how many discs are in
          the release. Leave them empty ("") if you don't know the release well enough.
        - "Genre": one main genre for the release, e.g. "Hard Rock".
        - "Compilation": true only for a various-artists compilation, whose "Album Artist" is then
          "Various Artists".

        Confidence (0–1) reflects how likely ALL filled-in fields are correct:
        - 0.9+  : title and artist explicit, release unambiguous
        - 0.6–0.9: song is clear but release details are inferred
        - 0.3–0.6: plausible guess from partial or garbled information
        - <0.3  : mostly guesswork
        """;

    public const string DefaultUserPrompt = "File paths: " + FilePathsPlaceholder;

    /// <summary>Sets the LLM's role and ground rules; sent as the system prompt.</summary>
    [Required, StringLength(20_000)]
    public string SystemPrompt { get; init; } = DefaultSystemPrompt;

    /// <summary>The message sent to the LLM. <see cref="FilePathsPlaceholder"/> is replaced with the file paths.</summary>
    [Required, StringLength(20_000)]
    public string UserPrompt { get; init; } = DefaultUserPrompt;
}

/// <summary>Which files count as music, and how they're put into the new library. The library folders are chosen on the Organise page.</summary>
public sealed record FileSystemSettings
{
    public const string DefaultMusicFileExtensions = ".mp3, .flac, .m4a, .aac, .ogg, .opus, .wma, .wav, .aif, .aiff, .ape, .wv";
    public const string DefaultNewLibraryStructure = @"{Artist}\{Album} ({Year})\{TrackNumber} {Title}";
    public const string DefaultMultiDiscLibraryStructure = @"{Artist}\{Album} ({Year})\Disk {DiscNumber}\{TrackNumber} {Title}";

    /// <summary>Extensions of the files treated as music, separated by commas.</summary>
    [Required, StringLength(500)]
    public string MusicFileExtensions { get; init; } = DefaultMusicFileExtensions;

    /// <summary>True to list only files with <see cref="MusicFileExtensions"/> on the Organise page; false to list every file.</summary>
    public bool OnlyShowMusicFiles { get; init; } = true;

    /// <summary>
    /// The extensions in <see cref="MusicFileExtensions"/> as a set, e.g. ".mp3", ".flac". Commas, semicolons
    /// or spaces may separate them, and the leading dot is optional. Matching ignores case.
    /// </summary>
    public IReadOnlySet<string> ParseMusicFileExtensions() =>
        MusicFileExtensions
            .Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(e => e.StartsWith('.') ? e : "." + e)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>True to remove the files' existing metadata tags (title, artist, album, ...) when they're organised into the new library.</summary>
    public bool ClearMetadataTags { get; init; } = true;

    /// <summary>
    /// True to replace a file already at a track's place in the new library; false to leave it and report the track
    /// as failed. The default for the Organise page's overwrite button, which can change it for a run.
    /// </summary>
    public bool OverwriteFiles { get; init; } = true;

    /// <summary>
    /// "Single disc file structure": the folder and file name pattern for tracks on a single-disc album.
    /// (Named before the multi-disc pattern was added, so it keeps its original name.)
    /// </summary>
    [Required, StringLength(500)]
    public string NewLibraryStructure { get; init; } = DefaultNewLibraryStructure;

    /// <summary>"Multi disc file structure": the folder and file name pattern for tracks on an album with more than one disc.</summary>
    [Required, StringLength(500)]
    public string MultiDiscLibraryStructure { get; init; } = DefaultMultiDiscLibraryStructure;

    /// <summary>
    /// The pattern for a track: the multi-disc one if it's on an album with more than one disc (its disc total,
    /// or its disc number, is more than 1), otherwise the single-disc one.
    /// </summary>
    public string LibraryStructureFor(Organise.TrackDetails track) =>
        Organise.TrackDetails.ParseTrackNumber(track.DiscTotal) > 1 || Organise.TrackDetails.ParseTrackNumber(track.DiscNumber) > 1
            ? MultiDiscLibraryStructure
            : NewLibraryStructure;
}
