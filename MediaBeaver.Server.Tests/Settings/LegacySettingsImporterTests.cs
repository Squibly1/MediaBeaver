using MediaBeaver.Server.Services.Llm;
using MediaBeaver.Server.Services.Settings;
using MediaBeaver.Server.Tests.Data;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MediaBeaver.Server.Tests.Settings;

public sealed class LegacySettingsImporterTests : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly IDataProtectionProvider _protection = new EphemeralDataProtectionProvider();

    private string LegacyPath => Path.Combine(_database.Folder, "settings.json");
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _database.Dispose();

    private LegacySettingsImporter CreateImporter() => new(
        _database.CreateContext(),
        Options.Create(new LegacySettingsImportOptions { LegacyFilePath = LegacyPath }),
        NullLogger<LegacySettingsImporter>.Instance);

    private EfSettingsStore CreateStore() =>
        new(_database.CreateContext(), _protection, NullLogger<EfSettingsStore>.Instance);

    /// <summary>A settings.json in the format the old JSON file store wrote.</summary>
    private async Task WriteLegacyFileAsync(string? protectedApiKey = null)
    {
        var keyJson = protectedApiKey is null ? "null" : $"\"{protectedApiKey}\"";
        await File.WriteAllTextAsync(LegacyPath, $$"""
            {
              "settings": {
                "connection": { "model": "claude-opus-5-5", "effort": "High", "maxRetries": 5 },
                "prompt": { "systemPrompt": "Old system prompt", "userPrompt": "Old: {FilePaths}" },
                "fileSystem": { "musicFileExtensions": ".mp3", "copyFiles": false, "newLibraryStructure": "{Band}\\{Title}" }
              },
              "protectedApiKey": {{keyJson}}
            }
            """, Ct);
    }

    [Fact]
    public async Task Imports_OldFile_WhenDatabaseHasNoSettings()
    {
        await WriteLegacyFileAsync();

        Assert.True(await CreateImporter().ImportIfNeededAsync(Ct));

        var settings = (await CreateStore().GetAsync(Ct)).Settings;
        Assert.Equal("claude-opus-5-5", settings.Connection.Model);
        Assert.Equal(LlmReasoningEffort.High, settings.Connection.Effort);
        Assert.Equal("Old system prompt", settings.Prompt.SystemPrompt);
        Assert.Equal("{Band}\\{Title}", settings.FileSystem.NewLibraryStructure);
        Assert.False(settings.FileSystem.CopyFiles);
        Assert.True(File.Exists(LegacyPath)); // the old file is left in place
    }

    [Fact]
    public async Task Imports_EncryptedKey_SoItStaysReadable()
    {
        // Encrypted the way the old store did it: same Data Protection purpose.
        var protectedKey = _protection.CreateProtector(EfSettingsStore.ApiKeyPurpose).Protect("sk-ant-from-file");
        await WriteLegacyFileAsync(protectedKey);

        await CreateImporter().ImportIfNeededAsync(Ct);

        Assert.Equal("sk-ant-from-file", await CreateStore().GetApiKeyAsync(Ct));
    }

    [Fact]
    public async Task DoesNothing_WhenDatabaseAlreadyHasSettings()
    {
        await CreateStore().SaveAsync(new UserSettings { Prompt = new() { UserPrompt = "Newer" } }, null, Ct);
        await WriteLegacyFileAsync();

        Assert.False(await CreateImporter().ImportIfNeededAsync(Ct));

        Assert.Equal("Newer", (await CreateStore().GetAsync(Ct)).Settings.Prompt.UserPrompt);
    }

    [Fact]
    public async Task DoesNothing_WhenNoOldFile()
    {
        Assert.False(await CreateImporter().ImportIfNeededAsync(Ct));

        await using var db = _database.CreateContext();
        Assert.False(await db.Settings.AnyAsync(Ct));
    }

    [Fact]
    public async Task CorruptOldFile_IsSkipped()
    {
        await File.WriteAllTextAsync(LegacyPath, "{ not json", Ct);

        Assert.False(await CreateImporter().ImportIfNeededAsync(Ct));
    }
}
