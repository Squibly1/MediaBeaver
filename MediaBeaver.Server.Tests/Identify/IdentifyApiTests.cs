using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using MediaBeaver.Server.Services.Identify;
using MediaBeaver.Server.Services.Llm;
using MediaBeaver.Server.Tests.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace MediaBeaver.Server.Tests.Identify;

/// <summary>Calls api/identify on the real app in memory, with a fake LLM that records what it's sent.</summary>
public sealed class IdentifyApiTests : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly FakeLlmClient _llm = new();
    private readonly WebApplicationFactory<Program> _factory;
    private readonly string _library;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public IdentifyApiTests()
    {
        _library = Path.Combine(_database.Folder, "Library");
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:MediaBeaver", _database.ConnectionString);
            builder.UseSetting("Settings:LegacyFilePath", Path.Combine(_database.Folder, "no-such-settings.json"));
            builder.ConfigureTestServices(services => services.AddSingleton<ILlmClient>(_llm));
        });
    }

    public void Dispose()
    {
        _factory.Dispose();
        _database.Dispose();
    }

    private static string Album(string name) => Path.Combine("ACDC", "Back In Black", name);

    private async Task<HttpClient> CreateClientWithSettingsAsync(string? apiKey = "sk-test")
    {
        var client = _factory.CreateClient();
        var settings = new
        {
            connection = new { model = "claude-haiku-5-5", effort = "High", maxRetries = 3 },
            prompt = new { systemPrompt = "You identify music.", userPrompt = "Identify these: {FilePaths}" },
            fileSystem = new { musicFileExtensions = ".mp3", onlyShowMusicFiles = true, newLibraryStructure = "{Band}" },
        };
        (await client.PutAsJsonAsync("/api/settings", new { settings, apiKey }, Ct)).EnsureSuccessStatusCode();
        return client;
    }

    private Task<HttpResponseMessage> IdentifyAsync(HttpClient client, string[] relativePaths) =>
        client.PostAsJsonAsync("/api/identify", new { libraryPath = _library, relativePaths }, Ct);

    private string TrackJson(string relativePath, string title, string number, double confidence) =>
        JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["File path"] = relativePath,
            ["Title"] = title,
            ["Artist"] = "AC/DC",
            ["Album"] = "Back in Black",
            ["Album Artist"] = "AC/DC",
            ["Track number"] = number,
            ["Track total"] = "10",
            ["Disc number"] = "1",
            ["Disc total"] = "",
            ["Year/Date"] = "1980",
            ["Genre"] = "Hard Rock",
            ["Compilation"] = false,
            ["Confidence"] = confidence,
        });

    [Fact]
    public async Task Identify_SendsTheSettingsPromptsAndReturnsTheTracks()
    {
        var client = await CreateClientWithSettingsAsync();
        _llm.Reply = $$"""{ "tracks": [ {{TrackJson(Album("01 Hells Bells.mp3"), "Hells Bells", "1", 0.95)}} ] }""";

        var response = await IdentifyAsync(client, [Album("01 Hells Bells.mp3"), Album("02 Shoot to Thrill.mp3")]);

        response.EnsureSuccessStatusCode();
        var sent = Assert.Single(_llm.Requests);
        Assert.Equal("You identify music.", sent.SystemPrompt);
        var expectedPrompt = "Identify these: \n" + Album("01 Hells Bells.mp3") + "\n" + Album("02 Shoot to Thrill.mp3");
        Assert.Equal(expectedPrompt, Assert.Single(sent.Messages).Content);
        Assert.DoesNotContain(_library, sent.Messages[0].Content); // only paths from the library folder are sent
        Assert.Equal("claude-haiku-5-5", sent.Model);
        Assert.Equal(LlmReasoningEffort.High, sent.ReasoningEffort);
        Assert.Equal(new LlmConnection("sk-test", 3), sent.Connection);
        Assert.NotNull(sent.ResponseJsonSchema);

        var json = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var track = Assert.Single(json.GetProperty("tracks").EnumerateArray());
        Assert.Equal(Album("01 Hells Bells.mp3"), track.GetProperty("relativePath").GetString());
        Assert.Equal("Hells Bells", track.GetProperty("title").GetString());
        Assert.Equal("AC/DC", track.GetProperty("albumArtist").GetString());
        Assert.Equal("1", track.GetProperty("trackNumber").GetString());
        Assert.Equal("1980", track.GetProperty("year").GetString());
        Assert.Equal("10", track.GetProperty("trackTotal").GetString());
        Assert.Equal("1", track.GetProperty("discNumber").GetString());
        Assert.Equal("", track.GetProperty("discTotal").GetString());
        Assert.Equal("Hard Rock", track.GetProperty("genre").GetString());
        Assert.False(track.GetProperty("compilation").GetBoolean());
        Assert.Equal(0.95, track.GetProperty("confidence").GetDouble());
        // The LLM left the second file out of its reply
        Assert.Equal([Album("02 Shoot to Thrill.mp3")],
            json.GetProperty("unidentified").EnumerateArray().Select(p => p.GetString()));
    }

    [Fact]
    public async Task Identify_AlwaysUsesTheModelFromSettings_EvenIfTheRequestNamesAnother()
    {
        var client = await CreateClientWithSettingsAsync();

        // The model can only be chosen in Settings, so one named in the request is ignored
        var request = new { libraryPath = _library, relativePaths = new[] { Album("01 Hells Bells.mp3") }, model = "claude-opus-5-5" };
        (await client.PostAsJsonAsync("/api/identify", request, Ct)).EnsureSuccessStatusCode();

        Assert.Equal("claude-haiku-5-5", Assert.Single(_llm.Requests).Model);
    }

    [Fact]
    public async Task Identify_FilesFromTwoFolders_Returns400WithoutCallingTheLlm()
    {
        var client = await CreateClientWithSettingsAsync();

        var response = await IdentifyAsync(client, [Album("01 Hells Bells.mp3"), Path.Combine("Abba", "Waterloo.mp3")]);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(_llm.Requests);
    }

    [Fact]
    public async Task Identify_PathOutsideTheLibrary_Returns400()
    {
        var client = await CreateClientWithSettingsAsync();

        var response = await IdentifyAsync(client, [Path.Combine("..", "secret.mp3")]);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(_llm.Requests);
    }

    [Fact]
    public async Task Identify_WithNoApiKeySaved_Returns400AskingForOne()
    {
        var client = await CreateClientWithSettingsAsync(apiKey: null);

        var response = await IdentifyAsync(client, [Album("01 Hells Bells.mp3")]);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Contains("API key", problem.GetProperty("title").GetString());
        Assert.Empty(_llm.Requests);
    }

    [Fact]
    public async Task Identify_WhenTheLlmFails_Returns502WithTheReason()
    {
        var client = await CreateClientWithSettingsAsync();
        _llm.Error = new LlmException(LlmErrorKind.RateLimited, "Fake", "Claude rate limit reached.");

        var response = await IdentifyAsync(client, [Album("01 Hells Bells.mp3")]);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal("Claude rate limit reached.", problem.GetProperty("title").GetString());
    }

    private string Reply(params (string Path, string Title)[] tracks) =>
        $$"""{ "tracks": [ {{string.Join(", ", tracks.Select((t, i) => TrackJson(t.Path, t.Title, $"{i + 1}", 0.9)))}} ] }""";

    private static string[] Titles(JsonElement result) =>
        [.. result.GetProperty("tracks").EnumerateArray().Select(t => t.GetProperty("title").GetString()!).Order()];

    [Fact]
    public async Task Identify_AFileIdentifiedBefore_IsAnsweredWithoutAskingTheLlm()
    {
        var client = await CreateClientWithSettingsAsync();
        _llm.Reply = Reply((Album("01 Hells Bells.mp3"), "Hells Bells"));
        (await IdentifyAsync(client, [Album("01 Hells Bells.mp3")])).EnsureSuccessStatusCode();

        // Asked again, in a different case: Windows paths ignore case
        var response = await IdentifyAsync(client, [Album("01 HELLS BELLS.mp3")]);

        response.EnsureSuccessStatusCode();
        Assert.Single(_llm.Requests);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var track = Assert.Single(json.GetProperty("tracks").EnumerateArray());
        Assert.Equal(Album("01 HELLS BELLS.mp3"), track.GetProperty("relativePath").GetString()); // as the page sent it
        Assert.Equal("Hells Bells", track.GetProperty("title").GetString());
        Assert.Equal("10", track.GetProperty("trackTotal").GetString());
        Assert.Equal("Hard Rock", track.GetProperty("genre").GetString());
        Assert.Equal(0.9, track.GetProperty("confidence").GetDouble());
    }

    [Fact]
    public async Task Identify_WithRefresh_AsksTheLlmAgain_AndRemembersTheNewAnswer()
    {
        var client = await CreateClientWithSettingsAsync();
        _llm.Reply = Reply((Album("01 Hells Bells.mp3"), "Hells Bells"));
        (await IdentifyAsync(client, [Album("01 Hells Bells.mp3")])).EnsureSuccessStatusCode();

        _llm.Reply = Reply((Album("01 Hells Bells.mp3"), "Hells Bells (Remastered)"));
        var refreshed = await client.PostAsJsonAsync(
            "/api/identify", new { libraryPath = _library, relativePaths = new[] { Album("01 Hells Bells.mp3") }, refresh = true }, Ct);

        refreshed.EnsureSuccessStatusCode();
        Assert.Equal(2, _llm.Requests.Count);
        Assert.Equal(["Hells Bells (Remastered)"], Titles(await refreshed.Content.ReadFromJsonAsync<JsonElement>(Ct)));

        // Without refresh, the new answer is what's remembered
        var again = await IdentifyAsync(client, [Album("01 Hells Bells.mp3")]);
        Assert.Equal(2, _llm.Requests.Count);
        Assert.Equal(["Hells Bells (Remastered)"], Titles(await again.Content.ReadFromJsonAsync<JsonElement>(Ct)));
    }

    [Fact]
    public async Task Identify_SomeFilesIdentifiedBefore_SendsOnlyTheOthers()
    {
        var client = await CreateClientWithSettingsAsync();
        _llm.Reply = Reply((Album("01 Hells Bells.mp3"), "Hells Bells"));
        (await IdentifyAsync(client, [Album("01 Hells Bells.mp3")])).EnsureSuccessStatusCode();
        _llm.Reply = Reply((Album("02 Shoot to Thrill.mp3"), "Shoot to Thrill"));

        var response = await IdentifyAsync(client, [Album("01 Hells Bells.mp3"), Album("02 Shoot to Thrill.mp3")]);

        response.EnsureSuccessStatusCode();
        Assert.Equal("Identify these: \n" + Album("02 Shoot to Thrill.mp3"), _llm.Requests[^1].Messages[0].Content);
        Assert.Equal(["Hells Bells", "Shoot to Thrill"], Titles(await response.Content.ReadFromJsonAsync<JsonElement>(Ct)));
    }

    [Fact]
    public async Task Identify_EveryFileIdentifiedBefore_NeedsNoApiKey()
    {
        var client = await CreateClientWithSettingsAsync();
        _llm.Reply = Reply((Album("01 Hells Bells.mp3"), "Hells Bells"));
        (await IdentifyAsync(client, [Album("01 Hells Bells.mp3")])).EnsureSuccessStatusCode();
        client = await CreateClientWithSettingsAsync(apiKey: ""); // removes the saved key

        var response = await IdentifyAsync(client, [Album("01 Hells Bells.mp3")]);

        response.EnsureSuccessStatusCode();
        Assert.Single(_llm.Requests);
    }

    [Fact]
    public async Task Identify_FilesTheLlmLeftOut_AreSentAgainNextTime()
    {
        var client = await CreateClientWithSettingsAsync();
        _llm.Reply = Reply((Album("01 Hells Bells.mp3"), "Hells Bells"));
        (await IdentifyAsync(client, [Album("01 Hells Bells.mp3"), Album("02 Shoot to Thrill.mp3")])).EnsureSuccessStatusCode();

        (await IdentifyAsync(client, [Album("01 Hells Bells.mp3"), Album("02 Shoot to Thrill.mp3")])).EnsureSuccessStatusCode();

        Assert.Equal("Identify these: \n" + Album("02 Shoot to Thrill.mp3"), _llm.Requests[^1].Messages[0].Content);
    }

    [Fact]
    public async Task Forget_ForgetsTheFiles_SoTheyAreSentToTheLlmAgain()
    {
        var client = await CreateClientWithSettingsAsync();
        _llm.Reply = Reply((Album("01 Hells Bells.mp3"), "Hells Bells"), (Album("02 Shoot to Thrill.mp3"), "Shoot to Thrill"));
        (await IdentifyAsync(client, [Album("01 Hells Bells.mp3"), Album("02 Shoot to Thrill.mp3")])).EnsureSuccessStatusCode();

        var forget = await client.PostAsJsonAsync("/api/identify/forget",
            new { relativePaths = new[] { Album("01 hells bells.mp3"), Album("Never identified.mp3") } }, Ct);

        forget.EnsureSuccessStatusCode();
        Assert.Equal(1, (await forget.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("forgotten").GetInt32());
        _llm.Reply = Reply((Album("01 Hells Bells.mp3"), "Hells Bells (again)"));
        var response = await IdentifyAsync(client, [Album("01 Hells Bells.mp3"), Album("02 Shoot to Thrill.mp3")]);
        Assert.Equal(2, _llm.Requests.Count);
        Assert.Equal("Identify these: \n" + Album("01 Hells Bells.mp3"), _llm.Requests[^1].Messages[0].Content);
        Assert.Equal(["Hells Bells (again)", "Shoot to Thrill"], Titles(await response.Content.ReadFromJsonAsync<JsonElement>(Ct)));
    }

    [Fact]
    public async Task LibraryFiles_IncludeWhatTheLlmIdentifiedBefore()
    {
        var client = await CreateClientWithSettingsAsync();
        foreach (var name in new[] { "01 Hells Bells.mp3", "02 Shoot to Thrill.mp3" })
        {
            Directory.CreateDirectory(Path.Combine(_library, Album("")));
            await File.WriteAllBytesAsync(Path.Combine(_library, Album(name)), [], Ct);
        }
        _llm.Reply = Reply((Album("01 Hells Bells.mp3"), "Hells Bells"));
        (await IdentifyAsync(client, [Album("01 Hells Bells.mp3")])).EnsureSuccessStatusCode();

        var json = await client.GetFromJsonAsync<JsonElement>($"/api/library/files?path={Uri.EscapeDataString(_library)}", Ct);

        Assert.Equal(2, json.GetProperty("files").GetArrayLength());
        var track = Assert.Single(json.GetProperty("identified").EnumerateArray());
        Assert.Equal(Album("01 Hells Bells.mp3"), track.GetProperty("relativePath").GetString());
        Assert.Equal("Hells Bells", track.GetProperty("title").GetString());
    }

    [Fact]
    public async Task LibraryDelete_DeletesTheFilesAndEmptiedFolders_ButKeepsWhatTheLlmIdentified()
    {
        var client = await CreateClientWithSettingsAsync();
        var file = Path.Combine(_library, Album("01 Hells Bells.mp3"));
        var other = Path.Combine(_library, "Abba", "Waterloo.mp3");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        Directory.CreateDirectory(Path.GetDirectoryName(other)!);
        await File.WriteAllBytesAsync(file, [], Ct);
        await File.WriteAllBytesAsync(other, [], Ct);
        _llm.Reply = Reply((Album("01 Hells Bells.mp3"), "Hells Bells"));
        (await IdentifyAsync(client, [Album("01 Hells Bells.mp3")])).EnsureSuccessStatusCode();

        var response = await client.PostAsJsonAsync("/api/library/delete",
            new { libraryPath = _library, relativePaths = new[] { Album("01 Hells Bells.mp3") } }, Ct);

        response.EnsureSuccessStatusCode();
        var result = Assert.Single((await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("files").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, result.GetProperty("error").ValueKind);
        Assert.False(File.Exists(file));
        Assert.False(Directory.Exists(Path.Combine(_library, "ACDC")), "the emptied artist and album folders should go");
        Assert.True(File.Exists(other));
        // Still remembered: identifying it again doesn't ask the LLM
        (await IdentifyAsync(client, [Album("01 Hells Bells.mp3")])).EnsureSuccessStatusCode();
        Assert.Single(_llm.Requests);
    }

    [Fact]
    public async Task LibraryDelete_APathOutsideTheLibrary_Returns400()
    {
        var client = await CreateClientWithSettingsAsync();

        var response = await client.PostAsJsonAsync("/api/library/delete",
            new { libraryPath = _library, relativePaths = new[] { Path.Combine("..", "test.db") } }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(File.Exists(Path.Combine(_database.Folder, "test.db")));
    }

    [Fact]
    public void ResponseSchema_IsTheAgreedOutputFormat()
    {
        var expected = JsonNode.Parse("""
            {
              "type": "object",
              "properties": {
                "tracks": {
                  "type": "array",
                  "items": {
                    "type": "object",
                    "properties": {
                      "File path": { "type": "string" },
                      "Title": { "type": "string" },
                      "Artist": { "type": "string" },
                      "Album": { "type": "string" },
                      "Album Artist": { "type": "string" },
                      "Track number": { "type": "string" },
                      "Track total": { "type": "string" },
                      "Disc number": { "type": "string" },
                      "Disc total": { "type": "string" },
                      "Year/Date": { "type": "string" },
                      "Genre": { "type": "string" },
                      "Compilation": { "type": "boolean" },
                      "Confidence": { "type": "number" }
                    },
                    "required": [
                      "File path", "Title", "Artist", "Album", "Album Artist", "Track number", "Track total",
                      "Disc number", "Disc total", "Year/Date", "Genre", "Compilation", "Confidence"
                    ],
                    "additionalProperties": false
                  }
                }
              },
              "required": [ "tracks" ],
              "additionalProperties": false
            }
            """);

        var actual = JsonNode.Parse(LlmClientExtensions.CreateJsonSchema<LlmTrackList>().GetRawText());

        Assert.True(JsonNode.DeepEquals(expected, actual), actual?.ToJsonString());
    }

    [Fact]
    public void BuildUserPrompt_WithoutThePlaceholder_AddsThePathsAtTheEnd()
    {
        var prompt = TrackIdentifier.BuildUserPrompt("Name these songs.", [@"D:\Music\a.mp3", @"D:\Music\b.mp3"]);

        Assert.Equal("Name these songs.\nD:\\Music\\a.mp3\nD:\\Music\\b.mp3", prompt);
    }

    /// <summary>Records each request and replies with <see cref="Reply"/>, or throws <see cref="Error"/>.</summary>
    private sealed class FakeLlmClient : ILlmClient
    {
        public List<LlmRequest> Requests { get; } = [];
        public string Reply { get; set; } = """{ "tracks": [] }""";
        public LlmException? Error { get; set; }

        public string ProviderName => "Fake";

        public Task<LlmResponse> CompleteAsync(LlmRequest request, CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            if (Error is not null) throw Error;
            return Task.FromResult(new LlmResponse
            {
                Text = Reply,
                Model = request.Model ?? "fake-model",
                StopReason = LlmStopReason.Completed,
                Usage = new LlmUsage(1, 1),
            });
        }
    }
}
