using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using MediaBeaver.Server.Data;
using MediaBeaver.Server.Services.Settings;
using MediaBeaver.Server.Tests.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MediaBeaver.Server.Tests.Settings;

/// <summary>
/// Runs the real app in memory and calls api/settings over HTTP, with its own temp database.
/// The old settings.json path is pointed at a missing file so the real one is never read.
/// </summary>
public sealed class SettingsApiTests : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly WebApplicationFactory<Program> _factory;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public SettingsApiTests()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:MediaBeaver", _database.ConnectionString);
            builder.UseSetting("Settings:LegacyFilePath", Path.Combine(_database.Folder, "no-such-settings.json"));
        });
    }

    public void Dispose()
    {
        _factory.Dispose();
        _database.Dispose();
    }

    private static object ValidSettings(int maxRetries = 3, string effort = "High") => new
    {
        connection = new { model = "claude-haiku-5-5", effort, maxRetries },
        prompt = new { systemPrompt = "You are a librarian.", userPrompt = "Identify these files." },
        fileSystem = new { musicFileExtensions = ".mp3, .flac", copyFiles = true, newLibraryStructure = "{Band}\\{Title}" },
    };

    [Fact]
    public void App_UsesTheTestDatabase_NotTheRealOne()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MediaBeaverDbContext>();

        Assert.Equal(_database.ConnectionString, db.Database.GetConnectionString());
    }

    [Fact]
    public async Task Put_WritesTheSettingsRowToTheDatabase()
    {
        var client = _factory.CreateClient();

        (await client.PutAsJsonAsync("/api/settings", new { settings = ValidSettings(maxRetries: 7) }, Ct))
            .EnsureSuccessStatusCode();

        await using var db = _database.CreateContext();
        var row = await db.Settings.SingleAsync(Ct);
        Assert.Equal(7, row.Connection.MaxRetries);
        Assert.Equal("You are a librarian.", row.Prompt.SystemPrompt);
    }

    [Fact]
    public async Task Get_ReturnsDefaults()
    {
        var client = _factory.CreateClient();

        var json = await client.GetFromJsonAsync<JsonElement>("/api/settings", Ct);

        var connection = json.GetProperty("settings").GetProperty("connection");
        Assert.Equal("claude-haiku-5-5", connection.GetProperty("model").GetString());
        Assert.Equal("Medium", connection.GetProperty("effort").GetString());
        Assert.False(json.GetProperty("hasApiKey").GetBoolean());
    }

    [Fact]
    public async Task Put_ThenGet_SavesSettings_AndNeverReturnsTheKey()
    {
        var client = _factory.CreateClient();

        var put = await client.PutAsJsonAsync("/api/settings",
            new { settings = ValidSettings(), apiKey = "sk-ant-top-secret" }, Ct);
        put.EnsureSuccessStatusCode();
        var getBody = await client.GetStringAsync("/api/settings", Ct);

        Assert.DoesNotContain("sk-ant-top-secret", await put.Content.ReadAsStringAsync(Ct));
        Assert.DoesNotContain("sk-ant-top-secret", getBody);
        var json = JsonDocument.Parse(getBody).RootElement;
        Assert.True(json.GetProperty("hasApiKey").GetBoolean());
        Assert.Equal(3, json.GetProperty("settings").GetProperty("connection").GetProperty("maxRetries").GetInt32());
        Assert.Equal("High", json.GetProperty("settings").GetProperty("connection").GetProperty("effort").GetString());
    }

    [Fact]
    public async Task GetApiKey_ReturnsTheSavedKey_Uncached()
    {
        var client = _factory.CreateClient();

        var before = await client.GetFromJsonAsync<JsonElement>("/api/settings/api-key", Ct);
        (await client.PutAsJsonAsync("/api/settings",
            new { settings = ValidSettings(), apiKey = "sk-ant-top-secret" }, Ct)).EnsureSuccessStatusCode();
        var response = await client.GetAsync("/api/settings/api-key", Ct);
        response.EnsureSuccessStatusCode();
        var after = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);

        Assert.Equal(JsonValueKind.Null, before.GetProperty("apiKey").ValueKind);
        Assert.Equal("sk-ant-top-secret", after.GetProperty("apiKey").GetString());
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task GetAndPut_IncludeTheDefaults_EvenAfterSavingCustomPrompts()
    {
        var client = _factory.CreateClient();

        var put = await client.PutAsJsonAsync("/api/settings", new { settings = ValidSettings() }, Ct);
        put.EnsureSuccessStatusCode();
        var putJson = await put.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var getJson = await client.GetFromJsonAsync<JsonElement>("/api/settings", Ct);

        foreach (var json in new[] { putJson, getJson })
        {
            var prompt = json.GetProperty("defaults").GetProperty("prompt");
            Assert.Equal(PromptSettings.DefaultSystemPrompt, prompt.GetProperty("systemPrompt").GetString());
            Assert.Equal(PromptSettings.DefaultUserPrompt, prompt.GetProperty("userPrompt").GetString());
            Assert.Equal("You are a librarian.",
                json.GetProperty("settings").GetProperty("prompt").GetProperty("systemPrompt").GetString());
        }
    }

    [Fact]
    public async Task Put_RetriesOutOfRange_Returns400WithFieldError()
    {
        var client = _factory.CreateClient();

        var response = await client.PutAsJsonAsync("/api/settings", new { settings = ValidSettings(maxRetries: 99) }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("MaxRetries", await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Put_BlankRequiredFields_Returns400()
    {
        var client = _factory.CreateClient();
        var settings = new
        {
            connection = new { model = "claude-haiku-5-5", effort = "Medium", maxRetries = 2 },
            prompt = new { systemPrompt = "", userPrompt = "File paths: {FilePaths}" },
            fileSystem = new { musicFileExtensions = "", copyFiles = true, newLibraryStructure = "" },
        };

        var response = await client.PutAsJsonAsync("/api/settings", new { settings }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync(Ct);
        Assert.Contains("SystemPrompt", body);
        Assert.Contains("NewLibraryStructure", body);
        Assert.Contains("MusicFileExtensions", body);
    }

    [Fact]
    public async Task UnknownApiAddress_Returns404_NotTheReactPage()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/no-such-endpoint", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task PageAddress_StillServesTheReactApp()
    {
        var webRoot = _factory.Services.GetRequiredService<IWebHostEnvironment>().WebRootPath;
        Assert.SkipUnless(File.Exists(Path.Combine(webRoot, "index.html")),
            "The React app hasn't been built (npm run build).");
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/settings", Ct);

        response.EnsureSuccessStatusCode();
        Assert.Contains("<div id=\"root\">", await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Put_UnknownEffort_Returns400()
    {
        var client = _factory.CreateClient();

        var response = await client.PutAsJsonAsync("/api/settings", new { settings = ValidSettings(effort: "Ludicrous") }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
