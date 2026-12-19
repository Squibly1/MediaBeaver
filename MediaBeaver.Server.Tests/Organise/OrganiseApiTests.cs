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

    private async Task<HttpClient> CreateClientAsync(bool clearMetadataTags = true, bool overwriteFiles = true)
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
                clearMetadataTags,
                overwriteFiles,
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
    public async Task Organise_CopiesTheFileAndTagsTheCopy_KeepingTheOriginal()
    {
        AddSongToLibrary(SongPath);
        var client = await CreateClientAsync();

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
    public async Task Organise_WithOverwriteOff_WhenAFileIsAlreadyThere_ReportsItAndLeavesBothFilesAlone()
    {
        AddSongToLibrary(SongPath);
        var existing = AddFileToNewLibrary(ExpectedNewPath, "already here");
        var client = await CreateClientAsync(overwriteFiles: false);

        var file = await SingleFileResultAsync(await OrganiseAsync(client, SongPath));

        Assert.Contains("already a file", file.GetProperty("error").GetString());
        Assert.Equal("Other", file.GetProperty("errorKind").GetString());
        Assert.Equal("already here", File.ReadAllText(existing));
        Assert.True(File.Exists(Path.Combine(_library, SongPath)), "a failure must keep the original");
    }

    [Fact]
    public async Task Organise_WithOverwriteOn_ReplacesTheFileAlreadyThere()
    {
        AddSongToLibrary(SongPath);
        var existing = AddFileToNewLibrary(ExpectedNewPath, "already here");
        var client = await CreateClientAsync(overwriteFiles: true);

        var file = await SingleFileResultAsync(await OrganiseAsync(client, SongPath));

        Assert.Equal(JsonValueKind.Null, file.GetProperty("error").ValueKind);
        using var replaced = TagLib.File.Create(existing);
        Assert.Equal("Hells Bells", replaced.Tag.Title);
        Assert.True(File.Exists(Path.Combine(_library, SongPath)), "the original should still be there");
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(existing)!)); // no temporary copy left behind
    }

    [Fact]
    public async Task Organise_WithOverwriteOn_WhenTaggingFails_KeepsTheFileAlreadyThere()
    {
        var fake = Path.Combine(_library, "fake.mp3");
        Directory.CreateDirectory(_library);
        File.WriteAllText(fake, "not really an mp3");
        var existing = AddFileToNewLibrary(ExpectedNewPath, "already here");
        var client = await CreateClientAsync(overwriteFiles: true);

        var file = await SingleFileResultAsync(await OrganiseAsync(client, "fake.mp3"));

        Assert.NotEqual(JsonValueKind.Null, file.GetProperty("error").ValueKind);
        Assert.Equal("already here", File.ReadAllText(existing));
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(existing)!));
    }

    [Fact]
    public async Task Files_ListsTheNewLibraryWithoutCopiesBeingTagged()
    {
        AddFileToNewLibrary(ExpectedNewPath, "x");
        AddFileToNewLibrary(Path.Combine("AC_DC", "Back in Black", ".01 Hells Bells.abc.mediabeaver.mp3"), "x");
        AddFileToNewLibrary("cover.jpg", "x"); // not music, and "Show music files only" is on
        var client = await CreateClientAsync();

        var json = await client.GetFromJsonAsync<JsonElement>($"/api/organise/files?path={Uri.EscapeDataString(_newLibrary)}", Ct);

        var file = Assert.Single(json.GetProperty("files").EnumerateArray());
        Assert.Equal(ExpectedNewPath, file.GetProperty("relativePath").GetString());
    }

    [Fact]
    public async Task Files_ForANewLibraryThatDoesntExistYet_IsEmpty()
    {
        var client = await CreateClientAsync();

        var json = await client.GetFromJsonAsync<JsonElement>($"/api/organise/files?path={Uri.EscapeDataString(_newLibrary)}", Ct);

        Assert.Equal(0, json.GetProperty("files").GetArrayLength());
    }

    [Fact]
    public async Task Delete_DeletesTheFilesAndTheFoldersLeftEmpty()
    {
        var deleted = AddFileToNewLibrary(ExpectedNewPath, "x");
        var kept = AddFileToNewLibrary(Path.Combine("AC_DC", "Highway to Hell", "01 Highway to Hell.mp3"), "x");
        var client = await CreateClientAsync();

        var response = await client.PostAsJsonAsync("/api/organise/delete",
            new { newLibraryPath = _newLibrary, relativePaths = new[] { ExpectedNewPath } }, Ct);

        var file = await SingleFileResultAsync(response);
        Assert.Equal(JsonValueKind.Null, file.GetProperty("error").ValueKind);
        Assert.False(File.Exists(deleted));
        Assert.False(Directory.Exists(Path.GetDirectoryName(deleted)), "the emptied album folder should go");
        Assert.True(File.Exists(kept));
        Assert.True(Directory.Exists(_newLibrary), "the new library folder itself stays");
    }

    [Fact]
    public async Task Delete_APathOutsideTheNewLibrary_Returns400AndDeletesNothing()
    {
        var file = AddFileToNewLibrary(ExpectedNewPath, "x");
        AddSongToLibrary(SongPath);
        var client = await CreateClientAsync();

        var response = await client.PostAsJsonAsync("/api/organise/delete", new
        {
            newLibraryPath = _newLibrary,
            relativePaths = new[] { ExpectedNewPath, Path.Combine("..", "Library", SongPath) },
        }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(File.Exists(file));
        Assert.True(File.Exists(Path.Combine(_library, SongPath)));
    }

    [Fact]
    public async Task Plan_GivesWhereOrganisingWouldPutEachTrack_AndMatchesWhereItGoes()
    {
        AddSongToLibrary(SongPath);
        var client = await CreateClientAsync();

        var plan = await client.PostAsJsonAsync("/api/organise/plan",
            new { tracks = new[] { Track(SongPath), Track(SongPath, discNumber: "2", discTotal: "2") } }, Ct);

        plan.EnsureSuccessStatusCode();
        var files = (await plan.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("files").EnumerateArray().ToList();
        Assert.Equal(SongPath, files[0].GetProperty("relativePath").GetString());
        Assert.Equal(ExpectedNewPath, files[0].GetProperty("newRelativePath").GetString());
        Assert.Equal(Path.Combine("AC_DC", "Back in Black", "Disc 2", "01 Hells Bells.mp3"), files[1].GetProperty("newRelativePath").GetString());
        Assert.False(Directory.Exists(_newLibrary), "planning doesn't touch any file");
        // Organising puts the file exactly where the plan said
        var organised = await SingleFileResultAsync(await OrganiseAsync(client, SongPath));
        Assert.Equal(files[0].GetProperty("newRelativePath").GetString(), organised.GetProperty("newRelativePath").GetString());
    }

    private string AddFileToNewLibrary(string relativePath, string content)
    {
        var path = Path.Combine(_newLibrary, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }

    [Fact]
    public async Task Organise_AFileThatIsntRealAudio_FailsWithoutLeavingAHalfMadeCopy()
    {
        var fake = Path.Combine(_library, "fake.mp3");
        Directory.CreateDirectory(_library);
        File.WriteAllText(fake, "not really an mp3");
        var client = await CreateClientAsync();

        var file = await SingleFileResultAsync(await OrganiseAsync(client, "fake.mp3"));

        Assert.NotEqual(JsonValueKind.Null, file.GetProperty("error").ValueKind);
        Assert.Equal("Metadata", file.GetProperty("errorKind").GetString());
        Assert.True(File.Exists(fake), "a failed move must keep the original");
        Assert.False(File.Exists(Path.Combine(_newLibrary, ExpectedNewPath)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Organise_AnMp3WithJunkBeforeItsAudio_IsRepairedInTheCopy_AndTagged(bool brokenTag)
    {
        // What players skip but TagLib# trips on: a tag header claiming to be far bigger than the file, or junk
        var song = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Organise", "TestAudio", "song.mp3"));
        byte[] before = brokenTag
            ? [(byte)'I', (byte)'D', (byte)'3', 3, 0, 0, 0x7F, 0x7F, 0x7F, 0x7F, .. new byte[500]]
            : new byte[200_000];
        var original = Path.Combine(_library, "junk.mp3");
        Directory.CreateDirectory(_library);
        File.WriteAllBytes(original, [.. before, .. song]);
        var client = await CreateClientAsync();

        var file = await SingleFileResultAsync(await OrganiseAsync(client, "junk.mp3"));

        Assert.Equal(JsonValueKind.Null, file.GetProperty("error").ValueKind);
        using var copy = TagLib.File.Create(Path.Combine(_newLibrary, ExpectedNewPath));
        Assert.Equal("Hells Bells", copy.Tag.Title);
        Assert.True(copy.Properties.Duration > TimeSpan.Zero);
        Assert.Equal(before.Length + song.Length, new FileInfo(original).Length); // the original is untouched
    }

    [Fact]
    public async Task Organise_TwoTracksGoingToTheSamePlace_LeavesOutTheSecond_EvenWithOverwriteOn()
    {
        // Two copies of the same album: both identified as the same track, so both would go to one place
        var first = Path.Combine("Album", "01 - Hells Bells.mp3");
        var second = Path.Combine("Album (Remaster)", "01 Hells Bells.mp3");
        AddSongToLibrary(first);
        AddSongToLibrary(second);
        var client = await CreateClientAsync(overwriteFiles: true);

        var response = await OrganiseAsync(client, first, second);

        response.EnsureSuccessStatusCode();
        var files = (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("files").EnumerateArray().ToList();
        Assert.Equal(JsonValueKind.Null, files[0].GetProperty("error").ValueKind);
        Assert.Equal("Clash", files[1].GetProperty("errorKind").GetString());
        Assert.Equal(ExpectedNewPath, files[1].GetProperty("newRelativePath").GetString());
        Assert.Contains(first, files[1].GetProperty("error").GetString());
        // Only the first is in the new library; both originals are left alone
        Assert.True(File.Exists(Path.Combine(_library, first)));
        Assert.True(File.Exists(Path.Combine(_library, second)));
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(Path.Combine(_newLibrary, ExpectedNewPath))!));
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
        Assert.Equal("Other", files[0].GetProperty("errorKind").GetString());
        Assert.Equal(JsonValueKind.Null, files[1].GetProperty("errorKind").ValueKind);
        Assert.Equal(ExpectedNewPath, files[1].GetProperty("newRelativePath").GetString());
    }

    [Fact]
    public async Task Organise_APathOutsideTheLibrary_Returns400AndChangesNothing()
    {
        AddSongToLibrary(SongPath);
        var client = await CreateClientAsync();

        var response = await OrganiseAsync(client, SongPath, Path.Combine("..", "secret.mp3"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(File.Exists(Path.Combine(_library, SongPath)));
        Assert.False(Directory.Exists(_newLibrary));
    }
}
