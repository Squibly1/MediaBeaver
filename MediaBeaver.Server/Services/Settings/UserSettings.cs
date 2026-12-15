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
    [Required] public PathSettings Paths { get; init; } = new();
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
        - Always fill every field with your best guess. A human will review the results,
          so a plausible guess is more useful than a blank.
        - Return exactly one entry per input path and copy the path unchanged
          into "File path". If a path seems to name more than one song, pick the most
          likely interpretation and lower the confidence.

        Confidence (0–1) reflects how likely ALL filled-in fields are correct:
        - 0.9+  : title and artist explicit, release unambiguous
        - 0.6–0.9: song is clear but release details are inferred
        - 0.3–0.6: plausible guess from partial or garbled information
        - <0.3  : mostly guesswork
        """;

    public const string DefaultUserPrompt = "File paths: " + FilePathsPlaceholder;

    /// <summary>
    /// Send files that share a folder together in one request, instead of one request per file.
    /// Fewer requests means faster and cheaper identification.
    /// </summary>
    public bool GroupFilesByFolder { get; init; } = true;

    /// <summary>Sets the LLM's role and ground rules; sent as the system prompt.</summary>
    [Required, StringLength(20_000)]
    public string SystemPrompt { get; init; } = DefaultSystemPrompt;

    /// <summary>The message sent to the LLM. <see cref="FilePathsPlaceholder"/> is replaced with the file paths.</summary>
    [Required, StringLength(20_000)]
    public string UserPrompt { get; init; } = DefaultUserPrompt;
}

/// <summary>Where the library is and how organised files are laid out.</summary>
public sealed record PathSettings
{
    public const string DefaultStructure = @"{Band}\{Album}({Year})\{TrackNumber}{Title}";

    /// <summary>Root folder of the existing music library, used unless another is chosen.</summary>
    [Required, StringLength(1000)]
    public string DefaultLibraryFolder { get; init; } = "";

    /// <summary>Folder and file name pattern for organised files.</summary>
    [Required, StringLength(500)]
    public string DesiredStructure { get; init; } = DefaultStructure;
}
