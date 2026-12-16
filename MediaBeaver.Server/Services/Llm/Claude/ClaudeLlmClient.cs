using System.Text.Json;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Messages;
using Microsoft.Extensions.Options;

namespace MediaBeaver.Server.Services.Llm.Claude;

/// <summary>
/// <see cref="ILlmClient"/> backed by the Claude API, using the official Anthropic C# SDK.
/// </summary>
/// <remarks>
/// Uses the beta Messages endpoint so that server-side refusal fallback can be enabled
/// (see <see cref="ClaudeOptions.EnableRefusalFallback"/>).
/// </remarks>
public sealed class ClaudeLlmClient : ILlmClient
{
    public const string Provider = "Claude";
    internal const string RefusalFallbackBeta = "server-side-fallback-2026-07-01";

    private readonly IAnthropicClient _client;
    private readonly ClaudeOptions _options;
    private readonly ILogger<ClaudeLlmClient> _logger;

    public ClaudeLlmClient(IAnthropicClient client, IOptions<ClaudeOptions> options, ILogger<ClaudeLlmClient> logger)
    {
        _client = client;
        _options = options.Value;
        _logger = logger;
    }

    public string ProviderName => Provider;

    /// <summary>Creates the SDK client from settings. Used by dependency injection.</summary>
    public static IAnthropicClient CreateSdkClient(ClaudeOptions options)
    {
        // With no ApiKey, the SDK resolves credentials itself (ANTHROPIC_API_KEY, or an `ant auth login` profile).
        IAnthropicClient client = string.IsNullOrWhiteSpace(options.ApiKey)
            ? new AnthropicClient()
            : new AnthropicClient { ApiKey = options.ApiKey };

        if (!string.IsNullOrWhiteSpace(options.BaseUrl)) client = client.WithOptions(o => o with { BaseUrl = options.BaseUrl });
        if (options.MaxRetries is { } retries) client = client.WithOptions(o => o with { MaxRetries = retries });
        if (options.Timeout is { } timeout) client = client.WithOptions(o => o with { Timeout = timeout });
        return client;
    }

    public async Task<LlmResponse> CompleteAsync(LlmRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        Validate(request);

        var parameters = BuildParameters(request);

        BetaMessage message;
        try
        {
            message = await WithConnection(_client, request.Connection).Beta.Messages.Create(parameters, cancellationToken);
        }
        catch (Exception ex) when (TranslateException(ex, cancellationToken) is { } translated)
        {
            _logger.LogWarning(ex, "Claude request failed ({Kind}, status {StatusCode})", translated.Kind, translated.StatusCode);
            throw translated;
        }

        var response = MapResponse(message);
        _logger.LogDebug(
            "Claude reply from {Model}: stop={StopReason}, input={InputTokens} tokens, output={OutputTokens} tokens",
            response.Model, response.ProviderStopReason, response.Usage.InputTokens, response.Usage.OutputTokens);
        return response;
    }

    /// <summary>A copy of the SDK client with the request's own key and retries, when it has them.</summary>
    private static IAnthropicClient WithConnection(IAnthropicClient client, LlmConnection? connection)
    {
        if (connection is null) return client;
        if (!string.IsNullOrWhiteSpace(connection.ApiKey)) client = client.WithOptions(o => o with { ApiKey = connection.ApiKey });
        if (connection.MaxRetries is { } retries) client = client.WithOptions(o => o with { MaxRetries = retries });
        return client;
    }

    private static void Validate(LlmRequest request)
    {
        if (request.Messages.Count == 0)
            throw new ArgumentException("A request needs at least one message.", nameof(request));
        if (request.Messages[^1].Role != LlmRole.User)
            throw new ArgumentException("The last message must be from the user.", nameof(request));
        if (request.MaxOutputTokens is <= 0)
            throw new ArgumentException("MaxOutputTokens must be positive.", nameof(request));
    }

    internal MessageCreateParams BuildParameters(LlmRequest request)
    {
        var outputConfig = request.ResponseJsonSchema is { } schema
            ? new BetaOutputConfig
            {
                Effort = MapEffort(request.ReasoningEffort ?? _options.Effort),
                Format = new BetaJsonOutputFormat
                {
                    Schema = schema.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.Clone()),
                },
            }
            : new BetaOutputConfig { Effort = MapEffort(request.ReasoningEffort ?? _options.Effort) };

        var model = request.Model ?? _options.Model;
        var parameters = new MessageCreateParams
        {
            Model = model,
            MaxTokens = request.MaxOutputTokens ?? _options.MaxOutputTokens,
            Messages = request.Messages.Select(ToSdkMessage).ToList(),
            OutputConfig = outputConfig,
        };

        if (!string.IsNullOrEmpty(request.SystemPrompt))
            parameters = parameters with { System = request.SystemPrompt };

        if (_options.EnableRefusalFallback && SupportsRefusalFallback(model))
            parameters = parameters with { Betas = [RefusalFallbackBeta], Fallbacks = new Default() };

        return parameters;
    }

    /// <summary>
    /// Haiku models have no server-side refusal fallback (sending a fallback list returns a 400),
    /// so the fallback is only added for the other model families.
    /// </summary>
    internal static bool SupportsRefusalFallback(string model) =>
        !model.StartsWith("claude-haiku", StringComparison.OrdinalIgnoreCase);

    private static BetaMessageParam ToSdkMessage(LlmMessage message) => message.Role switch
    {
        LlmRole.User => new BetaUserMessageParam { Content = message.Content },
        LlmRole.Assistant => new BetaAssistantMessageParam { Content = message.Content },
        _ => throw new ArgumentOutOfRangeException(nameof(message), message.Role, "Unknown role."),
    };

    private static Effort MapEffort(LlmReasoningEffort effort) => effort switch
    {
        LlmReasoningEffort.Low => Effort.Low,
        LlmReasoningEffort.Medium => Effort.Medium,
        LlmReasoningEffort.High => Effort.High,
        LlmReasoningEffort.Max => Effort.Max,
        _ => throw new ArgumentOutOfRangeException(nameof(effort), effort, "Unknown effort."),
    };

    internal static LlmResponse MapResponse(BetaMessage message)
    {
        var text = string.Concat(message.Content
            .Select(block => block.TryPickText(out BetaTextBlock? t) ? t.Text : null)
            .Where(t => t is not null));

        // The SDK wraps open-ended string values (model, stop reason) in an ApiEnum; read the raw JSON string.
        var stopReason = message.StopReason is { } sr ? JsonSerializer.Deserialize<string>(sr.Json) : null;
        var model = JsonSerializer.Deserialize<string>(message.Model.Json) ?? "";

        return new LlmResponse
        {
            Text = text,
            Model = model,
            ResponseId = message.ID,
            ProviderStopReason = stopReason,
            StopReason = stopReason switch
            {
                "end_turn" or "stop_sequence" => LlmStopReason.Completed,
                "max_tokens" or "model_context_window_exceeded" => LlmStopReason.MaxTokens,
                "refusal" => LlmStopReason.Refused,
                _ => LlmStopReason.Other,
            },
            RefusalExplanation = message.StopDetails?.Explanation,
            Usage = new LlmUsage(message.Usage.InputTokens, message.Usage.OutputTokens),
        };
    }

    /// <summary>Maps Anthropic SDK exceptions to <see cref="LlmException"/>. Returns null to let the exception through.</summary>
    internal static LlmException? TranslateException(Exception ex, CancellationToken cancellationToken)
    {
        (LlmErrorKind Kind, string Message)? mapped = ex switch
        {
            // Caller cancelled: not an LLM failure, let OperationCanceledException propagate.
            OperationCanceledException when cancellationToken.IsCancellationRequested => null,

            AnthropicUnauthorizedException => (LlmErrorKind.Authentication,
                "Claude rejected the API key. Check the key on the Settings page."),
            AnthropicForbiddenException => (LlmErrorKind.PermissionDenied, "These Claude credentials are not allowed to make this request."),
            AnthropicNotFoundException => (LlmErrorKind.InvalidRequest, "Claude could not find the requested resource. Check the model name."),
            AnthropicRateLimitException => (LlmErrorKind.RateLimited, "Claude rate limit reached."),
            AnthropicOverloadedException => (LlmErrorKind.ProviderUnavailable, "Claude is temporarily overloaded."),
            AnthropicGatewayTimeoutException => (LlmErrorKind.Timeout, "Claude timed out."),
            Anthropic5xxException => (LlmErrorKind.ProviderUnavailable, "Claude had a server error."),
            Anthropic4xxException => (LlmErrorKind.InvalidRequest, "Claude rejected the request."),
            AnthropicIOException => (LlmErrorKind.Network, "Could not reach the Claude API."),
            OperationCanceledException => (LlmErrorKind.Timeout, "The Claude request timed out."),
            AnthropicServiceException => (LlmErrorKind.Unknown, "Claude request failed."),
            _ => null,
        };

        if (mapped is not { } m) return null;

        return new LlmException(m.Kind, Provider, $"{m.Message} {ex.Message}".Trim(), ex)
        {
            StatusCode = ex is AnthropicApiException api ? (int)api.StatusCode : null,
        };
    }
}
