namespace MediaBeaver.Server.Services.Llm;

/// <summary>Provider-neutral category of an LLM failure, so callers can react without knowing the provider.</summary>
public enum LlmErrorKind
{
    /// <summary>Credentials are missing or invalid.</summary>
    Authentication,

    /// <summary>Credentials are valid but not allowed to do this.</summary>
    PermissionDenied,

    /// <summary>The request was rejected as invalid (bad parameters, unknown model, too large, ...).</summary>
    InvalidRequest,

    /// <summary>Too many requests; still rate limited after the provider SDK's own retries.</summary>
    RateLimited,

    /// <summary>The provider had a server error or is overloaded. Usually worth retrying later.</summary>
    ProviderUnavailable,

    /// <summary>The provider could not be reached.</summary>
    Network,

    /// <summary>The request took too long.</summary>
    Timeout,

    /// <summary>The model replied, but not in the form the caller needed (e.g. invalid JSON, refused, truncated).</summary>
    InvalidResponse,

    Unknown,
}

public sealed class LlmException : Exception
{
    public LlmException(LlmErrorKind kind, string provider, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        Kind = kind;
        Provider = provider;
    }

    public LlmErrorKind Kind { get; }

    public string Provider { get; }

    /// <summary>HTTP status code from the provider, when there was one.</summary>
    public int? StatusCode { get; init; }

    /// <summary>True when retrying the same request later may succeed.</summary>
    public bool IsTransient => Kind is LlmErrorKind.RateLimited or LlmErrorKind.ProviderUnavailable
        or LlmErrorKind.Network or LlmErrorKind.Timeout;
}
