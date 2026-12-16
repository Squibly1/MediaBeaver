using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MediaBeaver.Server.Tests.Data;
using Microsoft.AspNetCore.Mvc.Testing;

namespace MediaBeaver.Server.Tests.Organise;

/// <summary>Calls api/organise on the real app in memory, organising real (tiny) audio files.</summary>
public sealed class OrganiseApiTests : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly WebApplicationFactory<Program> _factory;
    private readonly string _library;
    private readonly string _newLibrary;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public OrganiseApiTests()
    {
        _library = Path.Combine(_database.Folder, "Library");
        _newLibrary = Path.Combine(_database.Folder, "Sorted");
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

    private static readonly string SongPath = Path.Combine("Unsorted", "track01.mp3");
    private static string ExpectedNewPath => Path.Combine("AC_DC", "Back in Black", "01 Hells Bells.mp3");

    private void AddSongToLibrary(string relativePath)
    {
        var path = Path.Combine(_library, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Organise", "TestAudio", "song.mp3"), path);
    }

    private async Task<HttpClient> CreateClientAsync(bool copyFiles = true, bool clearMetadataTags = true)
    {
        var client = _factory.CreateClient();
        var settings = new
        {
            connection = new { model = "claude-haiku-5-5", effort = "Medium", maxRetries = 2 },
            prompt = new { systemPrompt = "sys", userPrompt = "{FilePaths}" },
            fileSystem = new
            {
                musicFileExtensions = ".mp3",
                onlyShowMusicFiles = true,
                copyFiles,
                clearMetadataTags,
                newLibraryStructure = @"{Band}\{Album}\{TrackNumber} {Title}",
                multiDiscLibraryStructure = @"{Band}\{Album}\Disc {DiscNumber}\{TrackNumber} {Title}",
            },
        };
        (await client.PutAsJsonAsync("/api/settings", new { settings }, Ct)).EnsureSuccessStatusCode();
        return client;
    }

    private static object Track(string relativePath) => Track(relativePath, discNumber: "", discTotal: "");

    private static object Track(string relativePath, string discNumber, string discTotal) => new
    {
        relativePath,
        title = "Hells Bells",
        artist = "AC/DC",
        album = "Back in Black",
        albumArtist = "AC/DC",
        trackNumber = "1",
        year = "1980",
        discNumber,
        discTotal,
    };

    private Task<HttpResponseMessage> OrganiseAsync(HttpClient client, params string[] relativePaths) =>
        client.PostAsJsonAsync("/api/organise",
            new { libraryPath = _library, newLibraryPath = _newLibrary, tracks = relativePaths.Select(Track) }, Ct);

    private static async Task<JsonElement> SingleFileResultAsync(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        return Assert.Single(json.GetProperty("files").EnumerateArray());
    }

    [Fact]
    public async Task Organise_WithCopyOn_CopiesTheFileAndTagsTheCopy()
    {
        AddSongToLibrary(SongPath);
        var client = await CreateClientAsync(copyFiles: true);

        var file = await SingleFileResultAsync(await OrganiseAsync(client, SongPath));

        Assert.Equal(ExpectedNewPath, file.GetProperty("newRelativePath").GetString());
        Assert.Equal(JsonValueKind.Null, file.GetProperty("error").ValueKind);
        Assert.True(File.Exists(Path.Combine(_library, SongPath)), "the original should still be there");
        using var copy = TagLib.File.Create(Path.Combine(_newLibrary, ExpectedNewPath));
        Assert.Equal("Hells Bells", copy.Tag.Title);
        Assert.Empty(copy.Tag.Genres); // "Delete existing metadata tags" is on
        using var original = TagLib.File.Create(Path.Combine(_library, SongPath));
        Assert.Equal("Old Title", original.Tag.Title); // the original's tags aren't touched
    }

    [Theory]
    [InlineData("1", "1", @"AC_DC\Back in Black\01 Hells Bells.mp3")]
    [InlineData("1", "", @"AC_DC\Back in Black\01 Hells Bells.mp3")]
    [InlineData("2", "2", @"AC_DC\Back in Black\Disc 2\01 Hells Bells.mp3")]
    [InlineData("2", "", @"AC_DC\Back in Black\Disc 2\01 Hells Bells.mp3")]
    public async Task Organise_UsesTheMultiDiscStructureOnlyForAlbumsWithMoreThanOneDisc(
        string discNumber, string discTotal, string expectedNewPath)
    {
        AddSongToLibrary(SongPath);
        var client = await CreateClientAsync();

        var response = await client.PostAsJsonAsync("/api/organise",
            new { libraryPath = _library, newLibraryPath = _newLibrary, tracks = new[] { Track(SongPath, discNumber, discTotal) } }, Ct);

        var file = await SingleFileResultAsync(response);
        Assert.Equal(expectedNewPath.Replace('\\', Path.DirectorySeparatorChar), file.GetProperty("newRelativePath").GetString());
    }

    [Fact]
    public async Task Organise_WithCopyOff_MovesTheFile()
    {
        AddSongToLibrary(SongPath);
        var client = await CreateClientAsync(copyFiles: false);

        await SingleFileResultAsync(await OrganiseAsync(client, SongPath));

        Assert.False(File.Exists(Path.Combine(_library, SongPath)), "the original should be gone");
        Assert.True(File.Exists(Path.Combine(_newLibrary, ExpectedNewPath)));
    }

    [Fact]
    public async Task Organise_WithClearTagsOff_KeepsTheOtherTags()
    {
        AddSongToLibrary(SongPath);
        var client = await CreateClientAsync(clearMetadataTags: false);

        await SingleFileResultAsync(await OrganiseAsync(client, SongPath));

        using var copy = TagLib.File.Create(Path.Combine(_newLibrary, ExpectedNewPath));
        Assert.Equal("Hells Bells", copy.Tag.Title);
        Assert.Equal(["Old Genre"], copy.Tag.Genres);
    }

    [Fact]
    public async Task Organise_WhenAFileIsAlreadyThere_ReportsItAndLeavesBothFilesAlone()
    {
        AddSongToLibrary(SongPath);
        var existing = Path.Combine(_newLibrary, ExpectedNewPath);
        Directory.CreateDirectory(Path.GetDirectoryName(existing)!);
        File.WriteAllText(existing, "already here");
        var client = await CreateClientAsync(copyFiles: false);

        var file = await SingleFileResultAsync(await OrganiseAsync(client, SongPath));

        Assert.Contains("already a file", file.GetProperty("error").GetString());
        Assert.Equal("already here", File.ReadAllText(existing));
        Assert.True(File.Exists(Path.Combine(_library, SongPath)), "a failed move must keep the original");
    }

    [Fact]
    public async Task Organise_AFileThatIsntRealAudio_FailsWithoutLeavingAHalfMadeCopy()
    {
        var fake = Path.Combine(_library, "fake.mp3");
        Directory.CreateDirectory(_library);
        File.WriteAllText(fake, "not really an mp3");
        var client = await CreateClientAsync(copyFiles: false);

        var file = await SingleFileResultAsync(await OrganiseAsync(client, "fake.mp3"));

        Assert.NotEqual(JsonValueKind.Null, file.GetProperty("error").ValueKind);
        Assert.True(File.Exists(fake), "a failed move must keep the original");
        Assert.False(File.Exists(Path.Combine(_newLibrary, ExpectedNewPath)));
    }

    [Fact]
    public async Task Organise_OneFileFailing_DoesntStopTheOthers()
    {
        AddSongToLibrary(SongPath);
        var client = await CreateClientAsync();

        var response = await OrganiseAsync(client, "missing.mp3", SongPath);

        var json = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var files = json.GetProperty("files").EnumerateArray().ToList();
        Assert.Contains("no longer", files[0].GetProperty("error").GetString());
        Assert.Equal(ExpectedNewPath, files[1].GetProperty("newRelativePath").GetString());
    }

    [Fact]
    public async Task Organise_APathOutsideTheLibrary_Returns400AndChangesNothing()
    {
        AddSongToLibrary(SongPath);
        var client = await CreateClientAsync(copyFiles: false);

        var response = await OrganiseAsync(client, SongPath, Path.Combine("..", "secret.mp3"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(File.Exists(Path.Combine(_library, SongPath)));
        Assert.False(Directory.Exists(_newLibrary));
    }
}
