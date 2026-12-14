namespace MediaBeaver.Server.Services.Settings;

/// <summary>What the Settings page sees: the settings, and whether an API key has been saved (never the key itself).</summary>
public sealed record SettingsSnapshot(UserSettings Settings, bool HasApiKey);

/// <summary>Loads and saves the user's settings.</summary>
public interface ISettingsStore
{
    Task<SettingsSnapshot> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>The saved API key, for server-side use only. Null when none is saved.</summary>
    Task<string?> GetApiKeyAsync(CancellationToken cancellationToken = default);

    /// <summary>Saves the settings.</summary>
    /// <param name="newApiKey">
    /// Null keeps the saved key; an empty or blank string removes it; anything else replaces it.
    /// </param>
    Task<SettingsSnapshot> SaveAsync(UserSettings settings, string? newApiKey, CancellationToken cancellationToken = default);
}
