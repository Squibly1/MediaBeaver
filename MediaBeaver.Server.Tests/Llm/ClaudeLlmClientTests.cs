using System.Net;
using Anthropic;
using MediaBeaver.Server.Services.Llm;
using MediaBeaver.Server.Services.Llm.Claude;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MediaBeaver.Server.Tests.Llm;

/// <summary>
/// Offline unit tests: the Anthropic SDK runs for real, but its HTTP traffic goes to <see cref="FakeHttpHandler"/>.
/// </summary>
public class ClaudeLlmClientTests
{
    private readonly FakeHttpHandler _http = new();

    private ClaudeLlmClient CreateClient(Action<ClaudeOptions>? configure = null)
    {
        var options = new ClaudeOptions();
        configure?.Invoke(options);

        var sdk = new AnthropicClient
        {
            ApiKey = "test-key",
            HttpClient = new HttpClient(_http),
            MaxRetries = 0, // fail fast on errors instead of retrying
        };
        return new ClaudeLlmClient(sdk, Options.Create(options), NullLogger<ClaudeLlmClient>.Instance);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task CompleteAsync_ReturnsTextUsageAndStopReason()
    {
        _http.RespondWithText("Hello from Claude");
        var client = CreateClient();

        var response = await client.CompleteAsync(LlmRequest.FromPrompt("Hi"), Ct);

        Assert.Equal("Hello from Claude", response.Text);
        Assert.Equal(LlmStopReason.Completed, response.StopReason);
        Assert.Equal("end_turn", response.ProviderStopReason);
        Assert.Equal("claude-haiku-5-5", response.Model);
        Assert.Equal("msg_test_123", response.ResponseId);
        Assert.Equal(new LlmUsage(42, 7), response.Usage);
    }

    [Fact]
    public async Task CompleteAsync_SendsConfiguredDefaultsToMessagesEndpoint()
    {
        _http.RespondWithText("ok");
        var client = CreateClient();

        await client.CompleteAsync(LlmRequest.FromPrompt("Name this song", systemPrompt: "You identify music."), Ct);

        var sent = Assert.Single(_http.Requests);
        Assert.Equal(HttpMethod.Post, sent.Method);
        Assert.EndsWith("/v1/messages", sent.Uri.AbsolutePath);
        Assert.Equal("Bearer test-key", sent.Headers["authorization"]);

        var body = sent.Json;
        Assert.Equal("claude-haiku-5-5", body.GetProperty("model").GetString());
        Assert.Equal(16000, body.GetProperty("max_tokens").GetInt32());
        Assert.Equal("You identify music.", body.GetProperty("system").GetString());
        Assert.Equal("medium", body.GetProperty("output_config").GetProperty("effort").GetString());

        var message = Assert.Single(body.GetProperty("messages").EnumerateArray());
        Assert.Equal("user", message.GetProperty("role").GetString());
        Assert.Equal("Name this song", message.GetProperty("content").GetString());
    }

    [Fact]
    public async Task CompleteAsync_WithAConnection_SendsItsApiKeyInsteadOfTheConfiguredOne()
    {
        _http.RespondWithText("ok");
        var client = CreateClient();

        await client.CompleteAsync(LlmRequest.FromPrompt("Hi") with { Connection = new LlmConnection("settings-key", 0) }, Ct);

        var headers = Assert.Single(_http.Requests).Headers.Values;
        Assert.Contains(headers, h => h.Contains("settings-key"));
        Assert.DoesNotContain(headers, h => h.Contains("test-key"));
    }

    [Fact]
    public void LlmConnection_ToString_HidesTheApiKey()
    {
        var request = LlmRequest.FromPrompt("Hi") with { Connection = new LlmConnection("sk-secret", 2) };

        Assert.DoesNotContain("sk-secret", request.ToString());
    }

    [Fact]
    public async Task CompleteAsync_RequestValuesOverrideConfiguredDefaults()
    {
        _http.RespondWithText("ok", model: "claude-sonnet-5-5");
        var client = CreateClient();

        await client.CompleteAsync(new LlmRequest
        {
            Messages = [LlmMessage.User("Hi")],
            Model = "claude-sonnet-5-5",
            MaxOutputTokens = 500,
            ReasoningEffort = LlmReasoningEffort.High,
        }, Ct);

        var body = _http.Requests[0].Json;
        Assert.Equal("claude-sonnet-5-5", body.GetProperty("model").GetString());
        Assert.Equal(500, body.GetProperty("max_tokens").GetInt32());
        Assert.Equal("high", body.GetProperty("output_config").GetProperty("effort").GetString());
    }

    [Fact]
    public async Task CompleteAsync_SendsMultiTurnConversationInOrder()
    {
        _http.RespondWithText("ok");
        var client = CreateClient();

        await client.CompleteAsync(new LlmRequest
        {
            Messages =
            [
                LlmMessage.User("What genre is Bohemian Rhapsody?"),
                LlmMessage.Assistant("Progressive rock."),
                LlmMessage.User("And who wrote it?"),
            ],
        }, Ct);

        var roles = _http.Requests[0].Json.GetProperty("messages").EnumerateArray()
            .Select(m => m.GetProperty("role").GetString()).ToArray();
        Assert.Equal(["user", "assistant", "user"], roles);
    }

    [Fact]
    public async Task CompleteAsync_WithRefusalFallbackEnabled_SendsFallbackBetaAndDefaultFallbacks()
    {
        _http.RespondWithText("ok");
        var client = CreateClient(o =>
        {
            o.Model = "claude-opus-5-5";
            o.EnableRefusalFallback = true;
        });

        await client.CompleteAsync(LlmRequest.FromPrompt("Hi"), Ct);

        var sent = _http.Requests[0];
        Assert.Contains(ClaudeLlmClient.RefusalFallbackBeta, sent.Headers["anthropic-beta"]);
        Assert.Equal("default", sent.Json.GetProperty("fallbacks").GetString());
    }

    [Theory]
    [InlineData(null)]                // the configured default model (Haiku)
    [InlineData("claude-haiku-5-5")]  // a request that overrides the model
    public async Task CompleteAsync_HaikuModel_NeverSendsFallbacks(string? requestModel)
    {
        _http.RespondWithText("ok");
        var client = CreateClient(o =>
        {
            o.Model = "claude-haiku-5-5";
            o.EnableRefusalFallback = true;
        });

        await client.CompleteAsync(new LlmRequest { Messages = [LlmMessage.User("Hi")], Model = requestModel }, Ct);

        var sent = _http.Requests[0];
        Assert.False(sent.Json.TryGetProperty("fallbacks", out _));
        Assert.False(sent.Headers.ContainsKey("anthropic-beta"));
    }

    [Fact]
    public async Task CompleteAsync_WithRefusalFallbackDisabled_OmitsFallbacks()
    {
        _http.RespondWithText("ok");
        var client = CreateClient(o => o.EnableRefusalFallback = false);

        await client.CompleteAsync(LlmRequest.FromPrompt("Hi"), Ct);

        var sent = _http.Requests[0];
        Assert.False(sent.Json.TryGetProperty("fallbacks", out _));
        Assert.False(sent.Headers.ContainsKey("anthropic-beta"));
    }

    [Fact]
    public async Task CompleteAsync_MaxTokensStop_IsReportedAsTruncated()
    {
        _http.RespondWithText("Partial answ", stopReason: "max_tokens");
        var client = CreateClient();

        var response = await client.CompleteAsync(LlmRequest.FromPrompt("Hi"), Ct);

        Assert.Equal(LlmStopReason.MaxTokens, response.StopReason);
    }

    [Fact]
    public async Task CompleteAsync_Refusal_IsReportedWithExplanation()
    {
        _http.RespondWithText("", stopReason: "refusal",
            stopDetailsJson: """{ "type": "refusal", "category": "cyber", "explanation": "Declined for safety." }""");
        var client = CreateClient();

        var response = await client.CompleteAsync(LlmRequest.FromPrompt("Hi"), Ct);

        Assert.Equal(LlmStopReason.Refused, response.StopReason);
        Assert.Equal("Declined for safety.", response.RefusalExplanation);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "authentication_error", LlmErrorKind.Authentication, false)]
    [InlineData(HttpStatusCode.Forbidden, "permission_error", LlmErrorKind.PermissionDenied, false)]
    [InlineData(HttpStatusCode.NotFound, "not_found_error", LlmErrorKind.InvalidRequest, false)]
    [InlineData(HttpStatusCode.BadRequest, "invalid_request_error", LlmErrorKind.InvalidRequest, false)]
    [InlineData(HttpStatusCode.TooManyRequests, "rate_limit_error", LlmErrorKind.RateLimited, true)]
    [InlineData(HttpStatusCode.InternalServerError, "api_error", LlmErrorKind.ProviderUnavailable, true)]
    [InlineData((HttpStatusCode)529, "overloaded_error", LlmErrorKind.ProviderUnavailable, true)]
    public async Task CompleteAsync_ApiErrors_AreTranslatedToLlmException(
        HttpStatusCode status, string errorType, LlmErrorKind expectedKind, bool expectedTransient)
    {
        _http.RespondWithError(status, errorType, "something went wrong");
        var client = CreateClient();

        var ex = await Assert.ThrowsAsync<LlmException>(() => client.CompleteAsync(LlmRequest.FromPrompt("Hi"), Ct));

        Assert.Equal(expectedKind, ex.Kind);
        Assert.Equal((int)status, ex.StatusCode);
        Assert.Equal(expectedTransient, ex.IsTransient);
        Assert.Equal("Claude", ex.Provider);
    }

    [Fact]
    public async Task CompleteAsync_WithNoMessages_ThrowsWithoutCallingApi()
    {
        var client = CreateClient();

        await Assert.ThrowsAsync<ArgumentException>(() => client.CompleteAsync(new LlmRequest { Messages = [] }, Ct));
        Assert.Empty(_http.Requests);
    }

    [Fact]
    public async Task CompleteAsync_EndingWithAssistantMessage_ThrowsWithoutCallingApi()
    {
        var client = CreateClient();
        var request = new LlmRequest { Messages = [LlmMessage.User("Hi"), LlmMessage.Assistant("Hello")] };

        await Assert.ThrowsAsync<ArgumentException>(() => client.CompleteAsync(request, Ct));
        Assert.Empty(_http.Requests);
    }
}
