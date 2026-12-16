using MediaBeaver.Server.Services.Settings;

namespace MediaBeaver.Server.Data.Entities;

/// <summary>
/// The single row in the Settings table. Each settings group is mapped as an EF complex type,
/// so its fields become columns of this row (e.g. Connection_Model, Prompt_SystemPrompt).
/// </summary>
public sealed class SettingsRecord
{
    /// <summary>There is only ever one settings row, with this id.</summary>
    public const int SingletonId = 1;

    public int Id { get; set; } = SingletonId;

    public ConnectionSettings Connection { get; set; } = new();
    public PromptSettings Prompt { get; set; } = new();
    public FileSystemSettings FileSystem { get; set; } = new();

    /// <summary>The API key, encrypted with ASP.NET Core Data Protection. Null when none is saved.</summary>
    public string? ProtectedApiKey { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
