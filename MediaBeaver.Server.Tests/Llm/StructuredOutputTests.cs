using Anthropic;
using MediaBeaver.Server.Services.Llm;
using MediaBeaver.Server.Services.Llm.Claude;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MediaBeaver.Server.Tests.Llm;

/// <summary>Tests for <see cref="LlmClientExtensions.CompleteJsonAsync{T}"/> and JSON Schema generation.</summary>
public class StructuredOutputTests
{
    /// <summary>Example of the kind of shape MediaBeaver will ask the model to fill in.</summary>
    public sealed record TrackGuess(string Artist, string Title, string? Album, int? Year, double Confidence);

    private readonly FakeHttpHandler _http = new();

    private ClaudeLlmClient CreateClient() => new(
        new AnthropicClient { ApiKey = "test-key", HttpClient = new HttpClient(_http), MaxRetries = 0 },
        Options.Create(new ClaudeOptions()),
        NullLogger<ClaudeLlmClient>.Instance);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public void CreateJsonSchema_ProducesClosedObjectWithAllPropertiesRequired()
    {
        var schema = LlmClientExtensions.CreateJsonSchema<TrackGuess>();

        Assert.Equal("object", schema.GetProperty("type").GetString());
        Assert.False(schema.GetProperty("additionalProperties").GetBoolean());

        var properties = schema.GetProperty("properties").EnumerateObject().Select(p => p.Name).ToArray();
        Assert.Equal(["artist", "title", "album", "year", "confidence"], properties);

        var required = schema.GetProperty("required").EnumerateArray().Select(r => r.GetString()).ToArray();
        Assert.Equal(properties, required);
    }

    [Fact]
    public void CreateJsonSchema_NumbersAreNumbersNotStrings()
    {
        var properties = LlmClientExtensions.CreateJsonSchema<TrackGuess>().GetProperty("properties");

        Assert.Equal("""["integer","null"]""", properties.GetProperty("year").GetProperty("type").GetRawText());
        Assert.Equal("\"number\"", properties.GetProperty("confidence").GetProperty("type").GetRawText());
        Assert.False(properties.GetProperty("year").TryGetProperty("pattern", out _));
    }

    [Fact]
    public async Task CompleteJsonAsync_SendsSchemaAndDeserializesReply()
    {
        _http.RespondWithText("""{"artist":"Queen","title":"Bohemian Rhapsody","album":"A Night at the Opera","year":1975,"confidence":0.97}""");
        var client = CreateClient();

        var guess = await client.CompleteJsonAsync<TrackGuess>(
            LlmRequest.FromPrompt("Identify: 01 - Queen - Bohemian Rhapsody.mp3"), Ct);

        Assert.Equal(new TrackGuess("Queen", "Bohemian Rhapsody", "A Night at the Opera", 1975, 0.97), guess);

        var format = _http.Requests[0].Json.GetProperty("output_config").GetProperty("format");
        Assert.Equal("json_schema", format.GetProperty("type").GetString());
        Assert.True(format.GetProperty("schema").GetProperty("properties").TryGetProperty("artist", out _));
    }

    [Fact]
    public async Task CompleteJsonAsync_InvalidJson_ThrowsInvalidResponse()
    {
        _http.RespondWithText("not json at all");
        var client = CreateClient();

        var ex = await Assert.ThrowsAsync<LlmException>(
            () => client.CompleteJsonAsync<TrackGuess>(LlmRequest.FromPrompt("Identify"), Ct));

        Assert.Equal(LlmErrorKind.InvalidResponse, ex.Kind);
    }

    [Fact]
    public async Task CompleteJsonAsync_TruncatedReply_ThrowsInvalidResponse()
    {
        _http.RespondWithText("""{"artist":"Que""", stopReason: "max_tokens");
        var client = CreateClient();

        var ex = await Assert.ThrowsAsync<LlmException>(
            () => client.CompleteJsonAsync<TrackGuess>(LlmRequest.FromPrompt("Identify"), Ct));

        Assert.Equal(LlmErrorKind.InvalidResponse, ex.Kind);
        Assert.Contains("cut off", ex.Message);
    }

    [Fact]
    public async Task AskAsync_ReturnsReplyText()
    {
        _http.RespondWithText("pong");
        var client = CreateClient();

        Assert.Equal("pong", await client.AskAsync("ping", cancellationToken: Ct));
    }
}
