using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MediaBeaver.Server.Tests.Data;
using Microsoft.AspNetCore.Mvc.Testing;

namespace MediaBeaver.Server.Tests.Folders;

/// <summary>Calls api/folders on the real app in memory (with its own temp database, like the settings API tests).</summary>
public sealed class FoldersApiTests : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly WebApplicationFactory<Program> _factory;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public FoldersApiTests()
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

    [Fact]
    public async Task Get_ListsSubfolders()
    {
        Directory.CreateDirectory(Path.Combine(_database.Folder, "Albums"));
        var client = _factory.CreateClient();

        var json = await client.GetFromJsonAsync<JsonElement>(
            "/api/folders?path=" + Uri.EscapeDataString(_database.Folder), Ct);

        var folder = Assert.Single(json.GetProperty("folders").EnumerateArray());
        Assert.Equal("Albums", folder.GetProperty("name").GetString());
        Assert.Equal("Folder", folder.GetProperty("kind").GetString());
        Assert.Equal(_database.Folder, json.GetProperty("path").GetString());
    }

    [Fact]
    public async Task Get_NoPath_ReturnsTheTopLevel()
    {
        var client = _factory.CreateClient();

        var json = await client.GetFromJsonAsync<JsonElement>("/api/folders", Ct);

        Assert.Equal(JsonValueKind.Null, json.GetProperty("path").ValueKind);
        Assert.NotEmpty(json.GetProperty("folders").EnumerateArray());
    }

    [Fact]
    public async Task Get_MissingFolder_Returns404WithMessage()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync(
            "/api/folders?path=" + Uri.EscapeDataString(Path.Combine(_database.Folder, "nope")), Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("doesn't exist", await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Get_RelativePath_Returns400()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/folders?path=Music", Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Enter a full path", await response.Content.ReadAsStringAsync(Ct));
    }
}
