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
    public const string DefaultText =
        """
        You are a music librarian. Identify each audio file from its file name, its folder path and any tags it already has.
        For each file, give the artist, album, track title, track number and release year.
        If you are not sure of a value, leave it empty rather than guessing, and give a confidence between 0 and 1.
        """;

    /// <summary>Hint to the LLM: files in the same folder are by the same artist.</summary>
    public bool SameFolderSameArtist { get; init; }

    /// <summary>Hint to the LLM: files in the same folder are from the same album.</summary>
    public bool SameFolderSameAlbum { get; init; }

    /// <summary>The instructions sent to the LLM to identify files.</summary>
    [Required, StringLength(20_000)]
    public string Text { get; init; } = DefaultText;
}

/// <summary>Where the library is and how the organised copy is laid out.</summary>
public sealed record PathSettings
{
    public const string DefaultStructure = @"{Band}\{Album}({year})\{TrackNumber}{Song}";

    /// <summary>Root folder of the existing music library.</summary>
    [StringLength(1000)]
    public string LibraryFolder { get; init; } = "";

    /// <summary>Folder that organised files are moved into.</summary>
    [StringLength(1000)]
    public string NewLibraryFolder { get; init; } = "";

    /// <summary>Folder and file name pattern for organised files.</summary>
    [StringLength(500)]
    public string DesiredStructure { get; init; } = DefaultStructure;
}
