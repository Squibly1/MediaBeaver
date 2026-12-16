using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MediaBeaver.Server.Tests.Data;
using Microsoft.AspNetCore.Mvc.Testing;

namespace MediaBeaver.Server.Tests.Library;

/// <summary>Calls api/library on the real app in memory (with its own temp database, like the other API tests).</summary>
public sealed class LibraryApiTests : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly WebApplicationFactory<Program> _factory;
    private readonly string _library;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public LibraryApiTests()
    {
        _library = Path.Combine(_database.Folder, "Library");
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

    private static string Url(string path) => "/api/library/files?path=" + Uri.EscapeDataString(path);

    [Fact]
    public async Task GetFiles_ListsRelativePaths()
    {
        Directory.CreateDirectory(Path.Combine(_library, "ACDC"));
        File.WriteAllText(Path.Combine(_library, "ACDC", "Hells Bells.mp3"), "");
        var client = _factory.CreateClient();

        var json = await client.GetFromJsonAsync<JsonElement>(Url(_library), Ct);

        var file = Assert.Single(json.GetProperty("files").EnumerateArray());
        Assert.Equal(Path.Combine("ACDC", "Hells Bells.mp3"), file.GetProperty("relativePath").GetString());
        Assert.False(json.GetProperty("truncated").GetBoolean());
    }

    private void CreateMixedLibrary()
    {
        Directory.CreateDirectory(Path.Combine(_library, "Album"));
        File.WriteAllText(Path.Combine(_library, "Album", "song.mp3"), "");
        File.WriteAllText(Path.Combine(_library, "Album", "cover.jpg"), "");
    }

    private static IEnumerable<string?> Names(JsonElement json) =>
        json.GetProperty("files").EnumerateArray().Select(f => Path.GetFileName(f.GetProperty("relativePath").GetString()));

    [Fact]
    public async Task GetFiles_ByDefault_ListsOnlyMusicFiles()
    {
        CreateMixedLibrary();
        var client = _factory.CreateClient();

        var json = await client.GetFromJsonAsync<JsonElement>(Url(_library), Ct);

        Assert.Equal(["song.mp3"], Names(json));
    }

    [Fact]
    public async Task GetFiles_OnlyShowMusicFilesOff_ListsEveryFile()
    {
        CreateMixedLibrary();
        var client = _factory.CreateClient();
        var settings = new
        {
            connection = new { model = "claude-haiku-5-5", effort = "Medium", maxRetries = 2 },
            prompt = new { systemPrompt = "sys", userPrompt = "user" },
            fileSystem = new { musicFileExtensions = ".mp3", onlyShowMusicFiles = false, copyFiles = true, newLibraryStructure = "{Band}" },
        };
        (await client.PutAsJsonAsync("/api/settings", new { settings }, Ct)).EnsureSuccessStatusCode();

        var json = await client.GetFromJsonAsync<JsonElement>(Url(_library), Ct);

        Assert.Equal(["cover.jpg", "song.mp3"], Names(json));
        Assert.Equal([false, true], json.GetProperty("files").EnumerateArray().Select(f => f.GetProperty("isMusic").GetBoolean()));
    }

    [Fact]
    public async Task GetFiles_MissingFolder_Returns404()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync(Url(Path.Combine(_library, "nope")), Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetFiles_NoPath_Returns400()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/library/files", Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Choose a library folder", await response.Content.ReadAsStringAsync(Ct));
    }
}
