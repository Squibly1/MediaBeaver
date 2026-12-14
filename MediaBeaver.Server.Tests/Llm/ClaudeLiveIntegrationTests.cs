using MediaBeaver.Server.Services.Llm;
using MediaBeaver.Server.Services.Llm.Claude;
using Microsoft.Extensions.Options;

namespace MediaBeaver.Server.Tests.Llm;

/// <summary>
/// Live tests that call the real Claude API. They cost a small amount of money, so they are skipped
/// unless the environment variable MEDIABEAVER_LIVE_LLM_TESTS=1 is set.
///
/// Credentials come from the usual places: an `ant auth login` profile, or ANTHROPIC_API_KEY.
///
///   $env:MEDIABEAVER_LIVE_LLM_TESTS = "1"
///   dotnet test --project MediaBeaver.Server.Tests --filter-trait "Category=Integration" --output Detailed
///
/// Every request and reply is written to the test output. A failing test always shows it;
/// for passing tests, add --output Detailed (as above).
/// </summary>
[Trait("Category", "Integration")]
public class ClaudeLiveIntegrationTests(ITestOutputHelper output)
{
    public sealed record TrackGuess(string Artist, string Title, string? Album, int? Year, double Confidence);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private ILlmClient CreateLiveClient()
    {
        Assert.SkipUnless(
            Environment.GetEnvironmentVariable("MEDIABEAVER_LIVE_LLM_TESTS") == "1",
            "Live Claude API tests are off. Set MEDIABEAVER_LIVE_LLM_TESTS=1 to run them.");

        var options = new ClaudeOptions { Effort = LlmReasoningEffort.Low, MaxOutputTokens = 2000 };
        var claude = new ClaudeLlmClient(ClaudeLlmClient.CreateSdkClient(options), Options.Create(options),
            new TestOutputLogger<ClaudeLlmClient>(output));
        return new LoggingLlmClient(claude, output);
    }

    [Fact]
    public async Task Live_SimplePrompt_GetsReply()
    {
        var client = CreateLiveClient();

        var response = await client.CompleteAsync(
            LlmRequest.FromPrompt("Reply with exactly one word: pong"), Ct);

        Assert.Equal(LlmStopReason.Completed, response.StopReason);
        Assert.Contains("pong", response.Text, StringComparison.OrdinalIgnoreCase);
        Assert.True(response.Usage.OutputTokens > 0);
    }

    [Fact]
    public async Task Live_IdentifiesTrackFromFileName_AsStructuredJson()
    {
        var client = CreateLiveClient();

        var guess = await client.CompleteJsonAsync<TrackGuess>(new LlmRequest
        {
            SystemPrompt = "You identify music tracks from file names. Confidence is between 0 and 1.",
            Messages = [LlmMessage.User("File: 'queen_-_bohemian_rhapsody_(remastered).mp3'")],
        }, Ct);

        output.WriteLine($"Parsed: {guess}");
        Assert.Equal("Queen", guess.Artist, ignoreCase: true);
        Assert.Contains("Bohemian Rhapsody", guess.Title, StringComparison.OrdinalIgnoreCase);
        Assert.InRange(guess.Confidence, 0, 1);
    }

    [Fact]
    public async Task Live_InvalidModel_ThrowsInvalidRequest()
    {
        var client = CreateLiveClient();

        var ex = await Assert.ThrowsAsync<LlmException>(() => client.CompleteAsync(
            new LlmRequest { Messages = [LlmMessage.User("Hi")], Model = "claude-no-such-model" }, Ct));

        Assert.Equal(LlmErrorKind.InvalidRequest, ex.Kind);
    }
}
