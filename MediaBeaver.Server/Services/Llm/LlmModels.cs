using System.Text.Json;

namespace MediaBeaver.Server.Services.Llm;

public enum LlmRole
{
    User,
    Assistant,
}

/// <summary>One turn in a conversation.</summary>
public sealed record LlmMessage(LlmRole Role, string Content)
{
    public static LlmMessage User(string content) => new(LlmRole.User, content);
    public static LlmMessage Assistant(string content) => new(LlmRole.Assistant, content);
}

/// <summary>
/// How hard the model should think before answering. Providers map this to their own setting
/// (for Claude, the "effort" level); providers without such a setting ignore it.
/// </summary>
public enum LlmReasoningEffort
{
    Low,
    Medium,
    High,
    Max,
}

/// <summary>How to reach the provider for one request. Null values keep the provider's configured value.</summary>
/// <param name="ApiKey">The API key to send.</param>
/// <param name="MaxRetries">How many times to retry rate-limit, overload and network errors.</param>
public sealed record LlmConnection(string? ApiKey, int? MaxRetries)
{
    /// <summary>Hides the key, so logging a request never writes it out.</summary>
    public override string ToString() =>
        $"LlmConnection {{ ApiKey = {(ApiKey is null ? "null" : "(hidden)")}, MaxRetries = {MaxRetries} }}";
}

/// <summary>A request to an <see cref="ILlmClient"/>.</summary>
public sealed record LlmRequest
{
    /// <summary>The conversation so far. Must contain at least one message and end with a user message.</summary>
    public required IReadOnlyList<LlmMessage> Messages { get; init; }

    /// <summary>Instructions that apply to the whole conversation.</summary>
    public string? SystemPrompt { get; init; }

    /// <summary>Overrides the provider's configured model for this request.</summary>
    public string? Model { get; init; }

    /// <summary>Overrides the provider's configured maximum reply length (in tokens).</summary>
    public int? MaxOutputTokens { get; init; }

    /// <summary>Overrides the provider's configured reasoning effort.</summary>
    public LlmReasoningEffort? ReasoningEffort { get; init; }

    /// <summary>
    /// When set, the model must reply with JSON matching this JSON Schema.
    /// Usually set for you by <see cref="LlmClientExtensions.CompleteJsonAsync{T}"/>.
    /// </summary>
    public JsonElement? ResponseJsonSchema { get; init; }

    /// <summary>Overrides the provider's configured credentials and retries, e.g. with those saved on the Settings page.</summary>
    public LlmConnection? Connection { get; init; }

    /// <summary>Convenience factory for a single-question request.</summary>
    public static LlmRequest FromPrompt(string prompt, string? systemPrompt = null) => new()
    {
        Messages = [LlmMessage.User(prompt)],
        SystemPrompt = systemPrompt,
    };
}

/// <summary>Why the model stopped producing output.</summary>
public enum LlmStopReason
{
    /// <summary>The model finished its reply normally.</summary>
    Completed,

    /// <summary>The reply was cut off because it hit the maximum output length.</summary>
    MaxTokens,

    /// <summary>The provider's safety systems declined the request.</summary>
    Refused,

    /// <summary>Any other reason; see <see cref="LlmResponse.ProviderStopReason"/>.</summary>
    Other,
}

public sealed record LlmUsage(long InputTokens, long OutputTokens);

/// <summary>The model's reply to an <see cref="LlmRequest"/>.</summary>
public sealed record LlmResponse
{
    /// <summary>The reply text (all text blocks joined).</summary>
    public required string Text { get; init; }

    /// <summary>The model that actually produced the reply (may differ from the one requested, e.g. after a fallback).</summary>
    public required string Model { get; init; }

    public required LlmStopReason StopReason { get; init; }

    /// <summary>The provider's own stop reason value, for logging and diagnostics.</summary>
    public string? ProviderStopReason { get; init; }

    /// <summary>When <see cref="StopReason"/> is <see cref="LlmStopReason.Refused"/>, the provider's explanation, if any.</summary>
    public string? RefusalExplanation { get; init; }

    public required LlmUsage Usage { get; init; }

    /// <summary>The provider's ID for this reply, for logging and support requests.</summary>
    public string? ResponseId { get; init; }
}
