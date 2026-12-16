using System.Text.Json;
using System.Text.Json.Serialization;
using MediaBeaver.Server.Data;
using MediaBeaver.Server.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MediaBeaver.Server.Services.Settings;

public sealed class LegacySettingsImportOptions
{
    public const string SectionName = "Settings";

    /// <summary>The settings.json file used before the database. Override with "Settings:LegacyFilePath".</summary>
    public string LegacyFilePath { get; set; } = Path.Combine(DatabaseOptions.AppDataFolder, "settings.json");
}

/// <summary>
/// One-time move from the old settings.json file to the database: if the database has no settings yet
/// and the old file exists, its settings (including the already-encrypted API key) are copied in.
/// The old file is left where it is, untouched; it is no longer read once the database has settings.
/// </summary>
public sealed class LegacySettingsImporter(
    MediaBeaverDbContext db, IOptions<LegacySettingsImportOptions> options, ILogger<LegacySettingsImporter> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public async Task<bool> ImportIfNeededAsync(CancellationToken cancellationToken = default)
    {
        var path = options.Value.LegacyFilePath;
        if (!File.Exists(path) || await db.Settings.AnyAsync(cancellationToken)) return false;

        LegacySettingsFile? legacy;
        try
        {
            await using var stream = File.OpenRead(path);
            legacy = await JsonSerializer.DeserializeAsync<LegacySettingsFile>(stream, JsonOptions, cancellationToken);
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Could not read old settings file {Path}; starting with default settings", path);
            return false;
        }

        if (legacy?.Settings is not { } settings) return false;

        db.Settings.Add(new SettingsRecord
        {
            Connection = settings.Connection,
            Prompt = settings.Prompt,
            FileSystem = settings.FileSystem,
            ProtectedApiKey = legacy.ProtectedApiKey, // same Data Protection purpose, so it stays readable
            UpdatedAt = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Imported settings from {Path} into the database", path);
        return true;
    }

    /// <summary>The old file's shape.</summary>
    private sealed record LegacySettingsFile(UserSettings? Settings, string? ProtectedApiKey);
}
