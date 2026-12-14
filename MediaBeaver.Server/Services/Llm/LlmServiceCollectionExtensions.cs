using MediaBeaver.Server.Services.Llm.Claude;
using Microsoft.Extensions.Options;

namespace MediaBeaver.Server.Services.Llm;

public static class LlmServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="ILlmClient"/> using the provider named in the "Llm:Provider" setting.
    /// To add a provider: implement <see cref="ILlmClient"/>, give it an options class, and add a case below.
    /// </summary>
    public static IServiceCollection AddLlmClient(this IServiceCollection services, IConfiguration configuration)
    {
        var llmOptions = configuration.GetSection(LlmOptions.SectionName).Get<LlmOptions>() ?? new LlmOptions();
        services.Configure<LlmOptions>(configuration.GetSection(LlmOptions.SectionName));

        switch (llmOptions.Provider.Trim().ToLowerInvariant())
        {
            case "claude":
            case "anthropic":
                services.Configure<ClaudeOptions>(configuration.GetSection(ClaudeOptions.SectionName));
                services.AddSingleton(sp => ClaudeLlmClient.CreateSdkClient(sp.GetRequiredService<IOptions<ClaudeOptions>>().Value));
                services.AddSingleton<ILlmClient, ClaudeLlmClient>();
                break;

            default:
                throw new InvalidOperationException(
                    $"Unknown LLM provider '{llmOptions.Provider}' in configuration setting '{LlmOptions.SectionName}:Provider'. Supported: Claude.");
        }

        return services;
    }
}
