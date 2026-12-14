using MediaBeaver.Server.Services.Llm.Claude;

namespace MediaBeaver.Server.Tests.Llm;

public class ClaudeSdkClientFactoryTests
{
    [Fact]
    public void CreateSdkClient_WithoutApiKey_DoesNotFailUntilFirstRequest()
    {
        // The app must be able to start on a machine with no Claude credentials configured;
        // the SDK resolves credentials (ANTHROPIC_API_KEY or an `ant auth login` profile) when a request is made.
        var client = ClaudeLlmClient.CreateSdkClient(new ClaudeOptions());

        Assert.NotNull(client);
    }

    [Fact]
    public void CreateSdkClient_AppliesBaseUrlRetriesAndTimeout()
    {
        var client = ClaudeLlmClient.CreateSdkClient(new ClaudeOptions
        {
            ApiKey = "test-key",
            BaseUrl = "https://gateway.example.test",
            MaxRetries = 5,
            Timeout = TimeSpan.FromMinutes(2),
        });

        Assert.Equal("https://gateway.example.test", client.BaseUrl);
        Assert.Equal(5, client.MaxRetries);
        Assert.Equal(TimeSpan.FromMinutes(2), client.Timeout);
    }
}
