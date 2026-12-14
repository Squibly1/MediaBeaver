namespace MediaBeaver.Server.Services.Llm.Claude;

/// <summary>Settings bound from the "Llm:Claude" configuration section.</summary>
public sealed class ClaudeOptions
{
    public const string SectionName = "Llm:Claude";

    /// <summary>
    /// Optional API key. Leave unset to let the Anthropic SDK find credentials itself: the
    /// ANTHROPIC_API_KEY environment variable, or a profile created with <c>ant auth login</c>.
    /// Never put a key in appsettings.json; use user-secrets or an environment variable.
    /// </summary>
    public string? ApiKey { get; set; }

    /// <summary>Optional API base URL override (e.g. a gateway). Leave unset for the Anthropic API.</summary>
    public string? BaseUrl { get; set; }

    /// <summary>Default model, used when a request doesn't name one.</summary>
    public string Model { get; set; } = "claude-haiku-5-5";

    /// <summary>Default maximum reply length in tokens.</summary>
    public int MaxOutputTokens { get; set; } = 16000;

    /// <summary>
    /// Default reasoning effort. Claude Haiku 5.5 (and Opus 5.5) default to Medium when none is sent;
    /// lower it to save tokens, raise it for harder identification work.
    /// </summary>
    public LlmReasoningEffort Effort { get; set; } = LlmReasoningEffort.Medium;

    /// <summary>
    /// When the safety systems decline a request, let the API retry it on a recommended fallback model
    /// within the same call (server-side refusal fallback). Supported on the current Opus, Sonnet and Fable models;
    /// Haiku models have no fallback, so it is never sent for them even when this is on.
    /// </summary>
    public bool EnableRefusalFallback { get; set; } = true;

    /// <summary>How many times the SDK retries rate-limit, overload and network errors. SDK default is 2.</summary>
    public int? MaxRetries { get; set; }

    /// <summary>
    /// How long to wait for a single request to finish before giving up (SDK default: 10 minutes).
    /// This is not a rate limit: you can send as many requests as you like.
    /// </summary>
    public TimeSpan? Timeout { get; set; }
}
