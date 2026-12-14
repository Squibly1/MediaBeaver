using MediaBeaver.Server.Services.Llm;
using MediaBeaver.Server.Services.Llm.Claude;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace MediaBeaver.Server.Tests.Llm;

/// <summary>Tests that configuration selects and configures the right provider.</summary>
public class LlmRegistrationTests
{
    private static ServiceProvider BuildProvider(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        return new ServiceCollection()
            .AddLogging()
            .AddLlmClient(configuration)
            .BuildServiceProvider();
    }

    [Fact]
    public void ClaudeProvider_ResolvesClaudeClientWithBoundOptions()
    {
        using var provider = BuildProvider(new()
        {
            ["Llm:Provider"] = "Claude",
            ["Llm:Claude:ApiKey"] = "test-key",
            ["Llm:Claude:Model"] = "claude-sonnet-5-5",
            ["Llm:Claude:Effort"] = "High",
            ["Llm:Claude:MaxOutputTokens"] = "2000",
        });

        var client = provider.GetRequiredService<ILlmClient>();
        var options = provider.GetRequiredService<IOptions<ClaudeOptions>>().Value;

        Assert.IsType<ClaudeLlmClient>(client);
        Assert.Equal("Claude", client.ProviderName);
        Assert.Equal("claude-sonnet-5-5", options.Model);
        Assert.Equal(LlmReasoningEffort.High, options.Effort);
        Assert.Equal(2000, options.MaxOutputTokens);
    }

    [Fact]
    public void NoProviderConfigured_DefaultsToClaude()
    {
        using var provider = BuildProvider(new() { ["Llm:Claude:ApiKey"] = "test-key" });

        Assert.IsType<ClaudeLlmClient>(provider.GetRequiredService<ILlmClient>());
    }

    [Fact]
    public void UnknownProvider_FailsAtStartupWithClearMessage()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => BuildProvider(new() { ["Llm:Provider"] = "SomethingElse" }));

        Assert.Contains("SomethingElse", ex.Message);
    }
}
