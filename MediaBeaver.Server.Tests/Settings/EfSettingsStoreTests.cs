using MediaBeaver.Server.Data.Entities;
using MediaBeaver.Server.Services.Llm;
using MediaBeaver.Server.Services.Settings;
using MediaBeaver.Server.Tests.Data;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace MediaBeaver.Server.Tests.Settings;

public sealed class EfSettingsStoreTests : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly IDataProtectionProvider _protection = new EphemeralDataProtectionProvider();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _database.Dispose();

    /// <summary>Each call gets its own DbContext, like separate web requests do.</summary>
    private EfSettingsStore CreateStore() =>
        new(_database.CreateContext(), _protection, NullLogger<EfSettingsStore>.Instance);

    private static UserSettings SampleSettings() => new()
    {
        Connection = new() { Model = "claude-sonnet-5-5", Effort = LlmReasoningEffort.High, MaxRetries = 4 },
        Prompt = new() { SystemPrompt = "You are a librarian.", UserPrompt = "Identify these." },
        FileSystem = new() { MusicFileExtensions = ".mp3", OnlyShowMusicFiles = false, CopyFiles = false, ClearMetadataTags = false, NewLibraryStructure = "{Band}\\{Title}", MultiDiscLibraryStructure = "{Band}\\{DiscNumber}\\{Title}" },
    };

    [Fact]
    public async Task Get_WithNothingSaved_ReturnsDefaults()
    {
        var snapshot = await CreateStore().GetAsync(Ct);

        Assert.Equal(new UserSettings(), snapshot.Settings);
        Assert.Equal("claude-haiku-5-5", snapshot.Settings.Connection.Model);
        Assert.False(snapshot.HasApiKey);
    }

    [Fact]
    public async Task DefaultPrompts_IncludeFilePathsPlaceholderAndGuidance()
    {
        var prompt = (await CreateStore().GetAsync(Ct)).Settings.Prompt;

        Assert.Equal("File paths: {FilePaths}", prompt.UserPrompt);
        Assert.StartsWith("You identify music tracks from file paths.", prompt.SystemPrompt);
        Assert.Contains("Confidence (0–1) reflects how likely ALL filled-in fields are correct", prompt.SystemPrompt);
    }

    [Fact]
    public async Task Save_ThenReadWithNewStore_RoundTrips()
    {
        await CreateStore().SaveAsync(SampleSettings(), newApiKey: null, Ct);

        var snapshot = await CreateStore().GetAsync(Ct);

        Assert.Equal(SampleSettings(), snapshot.Settings);
    }

    [Fact]
    public async Task SaveTwice_UpdatesTheSingleRow()
    {
        await CreateStore().SaveAsync(SampleSettings(), null, Ct);
        await CreateStore().SaveAsync(SampleSettings() with { Prompt = new() { UserPrompt = "Second" } }, null, Ct);

        await using var db = _database.CreateContext();
        var row = await db.Settings.SingleAsync(Ct);
        Assert.Equal(SettingsRecord.SingletonId, row.Id);
        Assert.Equal("Second", row.Prompt.UserPrompt);
    }

    [Fact]
    public async Task Effort_IsStoredByName()
    {
        await CreateStore().SaveAsync(SampleSettings(), null, Ct);

        await using var db = _database.CreateContext();
        var stored = await db.Database
            .SqlQuery<string>($"SELECT Connection_Effort AS Value FROM Settings")
            .SingleAsync(Ct);
        Assert.Equal("High", stored);
    }

    [Fact]
    public async Task ApiKey_IsEncryptedInTheDatabase_AndReadableByServer()
    {
        var snapshot = await CreateStore().SaveAsync(SampleSettings(), "sk-ant-secret-123", Ct);

        Assert.True(snapshot.HasApiKey);
        await using var db = _database.CreateContext();
        var stored = (await db.Settings.SingleAsync(Ct)).ProtectedApiKey;
        Assert.NotNull(stored);
        Assert.DoesNotContain("sk-ant-secret-123", stored);
        Assert.Equal("sk-ant-secret-123", await CreateStore().GetApiKeyAsync(Ct));
    }

    [Fact]
    public async Task Save_WithNullKey_KeepsSavedKey()
    {
        await CreateStore().SaveAsync(SampleSettings(), "sk-ant-keep-me", Ct);

        var snapshot = await CreateStore().SaveAsync(SampleSettings() with { Prompt = new() { UserPrompt = "Changed" } }, null, Ct);

        Assert.True(snapshot.HasApiKey);
        Assert.Equal("sk-ant-keep-me", await CreateStore().GetApiKeyAsync(Ct));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Save_WithBlankKey_RemovesSavedKey(string blank)
    {
        await CreateStore().SaveAsync(SampleSettings(), "sk-ant-remove-me", Ct);

        var snapshot = await CreateStore().SaveAsync(SampleSettings(), blank, Ct);

        Assert.False(snapshot.HasApiKey);
        Assert.Null(await CreateStore().GetApiKeyAsync(Ct));
    }

    [Fact]
    public async Task Save_TrimsKey()
    {
        await CreateStore().SaveAsync(SampleSettings(), "  sk-ant-padded  ", Ct);

        Assert.Equal("sk-ant-padded", await CreateStore().GetApiKeyAsync(Ct));
    }
}
