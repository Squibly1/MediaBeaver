namespace MediaBeaver.Server.Services.Llm;

/// <summary>
/// Provider-neutral client for calling a large language model.
/// Application code depends on this interface only; each provider (Claude, OpenAI, a local model, ...)
/// supplies its own implementation, selected through configuration (see <see cref="LlmServiceCollectionExtensions"/>).
/// </summary>
public interface ILlmClient
{
    /// <summary>Short name of the provider behind this client, e.g. "Claude".</summary>
    string ProviderName { get; }

    /// <summary>
    /// Sends a conversation to the model and returns its complete reply.
    /// </summary>
    /// <remarks>
    /// A refused or truncated reply is returned normally; check <see cref="LlmResponse.StopReason"/>.
    /// Transport and provider failures are thrown as <see cref="LlmException"/>.
    /// </remarks>
    Task<LlmResponse> CompleteAsync(LlmRequest request, CancellationToken cancellationToken = default);
}
