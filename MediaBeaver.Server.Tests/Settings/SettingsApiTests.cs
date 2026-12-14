using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace MediaBeaver.Server.Tests.Settings;

/// <summary>Runs the real app in memory and calls api/settings over HTTP, with the settings file in a temp folder.</summary>
public sealed class SettingsApiTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mb-settings-api-" + Guid.NewGuid().ToString("N"));
    private readonly WebApplicationFactory<Program> _factory;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public SettingsApiTests()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.UseSetting("Settings:FilePath", Path.Combine(_dir, "settings.json")));
    }

    public void Dispose()
    {
        _factory.Dispose();
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    private static object ValidSettings(int maxRetries = 3, string effort = "High") => new
    {
        connection = new { model = "claude-haiku-5-5", effort, maxRetries },
        prompt = new { sameFolderSameArtist = true, sameFolderSameAlbum = true, text = "Identify these files." },
        paths = new { libraryFolder = @"D:\Music", newLibraryFolder = @"D:\Sorted", desiredStructure = "{Band}\\{Song}" },
    };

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
    public async Task Put_RetriesOutOfRange_Returns400WithFieldError()
    {
        var client = _factory.CreateClient();

        var response = await client.PutAsJsonAsync("/api/settings", new { settings = ValidSettings(maxRetries: 99) }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("MaxRetries", await response.Content.ReadAsStringAsync(Ct));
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
