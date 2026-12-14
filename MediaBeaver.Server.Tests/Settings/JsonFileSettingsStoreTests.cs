using MediaBeaver.Server.Services.Llm;
using MediaBeaver.Server.Services.Settings;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MediaBeaver.Server.Tests.Settings;

public sealed class JsonFileSettingsStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mb-settings-" + Guid.NewGuid().ToString("N"));
    private readonly IDataProtectionProvider _protection = new EphemeralDataProtectionProvider();

    private string FilePath => Path.Combine(_dir, "settings.json");
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private JsonFileSettingsStore CreateStore() => new(
        Options.Create(new SettingsStoreOptions { FilePath = FilePath }), _protection,
        NullLogger<JsonFileSettingsStore>.Instance);

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    private static UserSettings SampleSettings() => new()
    {
        Connection = new() { Model = "claude-sonnet-5-5", Effort = LlmReasoningEffort.High, MaxRetries = 4 },
        Prompt = new() { SameFolderSameArtist = true, SameFolderSameAlbum = false, Text = "Identify these." },
        Paths = new() { LibraryFolder = @"D:\Music", NewLibraryFolder = @"D:\Sorted", DesiredStructure = "{Band}\\{Song}" },
    };

    [Fact]
    public async Task Get_WithNoFile_ReturnsDefaults()
    {
        var snapshot = await CreateStore().GetAsync(Ct);

        Assert.Equal(new UserSettings(), snapshot.Settings);
        Assert.Equal("claude-haiku-5-5", snapshot.Settings.Connection.Model);
        Assert.False(snapshot.HasApiKey);
    }

    [Fact]
    public async Task Save_ThenReadWithNewStore_RoundTrips()
    {
        await CreateStore().SaveAsync(SampleSettings(), newApiKey: null, Ct);

        var snapshot = await CreateStore().GetAsync(Ct);

        Assert.Equal(SampleSettings(), snapshot.Settings);
    }

    [Fact]
    public async Task ApiKey_IsEncryptedOnDisk_AndReadableByServer()
    {
        var store = CreateStore();

        var snapshot = await store.SaveAsync(SampleSettings(), "sk-ant-secret-123", Ct);

        Assert.True(snapshot.HasApiKey);
        Assert.DoesNotContain("sk-ant-secret-123", await File.ReadAllTextAsync(FilePath, Ct));
        Assert.Equal("sk-ant-secret-123", await store.GetApiKeyAsync(Ct));
    }

    [Fact]
    public async Task Save_WithNullKey_KeepsSavedKey()
    {
        var store = CreateStore();
        await store.SaveAsync(SampleSettings(), "sk-ant-keep-me", Ct);

        var snapshot = await store.SaveAsync(SampleSettings() with { Prompt = new() { Text = "Changed" } }, null, Ct);

        Assert.True(snapshot.HasApiKey);
        Assert.Equal("sk-ant-keep-me", await store.GetApiKeyAsync(Ct));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Save_WithBlankKey_RemovesSavedKey(string blank)
    {
        var store = CreateStore();
        await store.SaveAsync(SampleSettings(), "sk-ant-remove-me", Ct);

        var snapshot = await store.SaveAsync(SampleSettings(), blank, Ct);

        Assert.False(snapshot.HasApiKey);
        Assert.Null(await store.GetApiKeyAsync(Ct));
    }

    [Fact]
    public async Task Save_TrimsKey()
    {
        var store = CreateStore();

        await store.SaveAsync(SampleSettings(), "  sk-ant-padded  ", Ct);

        Assert.Equal("sk-ant-padded", await store.GetApiKeyAsync(Ct));
    }

    [Fact]
    public async Task Get_WithCorruptFile_ReturnsDefaults()
    {
        Directory.CreateDirectory(_dir);
        await File.WriteAllTextAsync(FilePath, "{ not json", Ct);

        var snapshot = await CreateStore().GetAsync(Ct);

        Assert.Equal(new UserSettings(), snapshot.Settings);
    }
}
