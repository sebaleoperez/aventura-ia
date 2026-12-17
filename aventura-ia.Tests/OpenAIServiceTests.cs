using System.Net;
using System.Text;

namespace aventura_ia.Tests;

public class OpenAIServiceTests
{
    [Fact]
    public async Task GenerateVideoAsync_ThrowsTimeoutWhenSubmissionExpires()
    {
        var handler = new StubHttpMessageHandler(async (_, cancellationToken) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        Settings settings = CreateVideoSettings();
        settings.VideoRequestTimeoutSeconds = 1;
        var service = new OpenAIService(settings, new HttpClient(handler));

        TimeoutException exception = await Assert.ThrowsAsync<TimeoutException>(
            () => service.GenerateVideoAsync("A mountain temple"));

        Assert.Contains("submit video generation", exception.Message);
        Assert.Contains("1 seconds", exception.Message);
    }

    [Fact]
    public async Task GenerateVideoAsync_ThrowsTimeoutWhenPollingExpires()
    {
        var handler = new StubHttpMessageHandler((request, _) =>
            Task.FromResult(request.Method == HttpMethod.Post
                ? JsonResponse("""{"id":"job-42"}""")
                : JsonResponse("""{"status":"running"}""")));
        Settings settings = CreateVideoSettings();
        settings.EnableVideoPolling = true;
        settings.VideoPollingIntervalSeconds = 60;
        settings.VideoPollingTimeoutSeconds = 1;
        var service = new OpenAIService(settings, new HttpClient(handler));

        TimeoutException exception = await Assert.ThrowsAsync<TimeoutException>(
            () => service.GenerateVideoAsync("A mountain temple"));

        Assert.Contains("job-42", exception.Message);
        Assert.Contains("timed out after 1 seconds", exception.Message);
        Assert.Contains("No status response was received", exception.Message);
    }

    [Fact]
    public async Task GenerateVideoAsync_PropagatesCallerCancellation()
    {
        var handler = new StubHttpMessageHandler(async (_, cancellationToken) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        OpenAIService service = CreateVideoService(handler);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.GenerateVideoAsync("A mountain temple", cancellation.Token));
    }

    [Fact]
    public async Task GenerateVideoAsync_PreservesErrorResponseDetails()
    {
        var handler = new StubHttpMessageHandler(
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests)
            {
                Content = new StringContent(
                    """{"error":{"code":"RateLimit","message":"Try again in 30 seconds"}}""",
                    Encoding.UTF8,
                    "application/json")
            }));
        OpenAIService service = CreateVideoService(handler);

        InvalidOperationException exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.GenerateVideoAsync("A mountain temple"));

        Assert.Contains("429", exception.Message);
        Assert.Contains("RateLimit", exception.Message);
        Assert.Contains("Try again in 30 seconds", exception.Message);
    }

    private static OpenAIService CreateVideoService(HttpMessageHandler handler)
    {
        return new OpenAIService(CreateVideoSettings(), new HttpClient(handler));
    }

    private static Settings CreateVideoSettings()
    {
        return new Settings
        {
            AzureOpenAiEndpoint = "https://chat.example.openai.azure.com/",
            AzureOpenAiApiKey = "chat-key",
            AzureOpenAiDeploymentId = "chat",
            SoraEndpoint = "https://video.example.openai.azure.com/",
            SoraApiKey = "video-key",
            SoraDeploymentId = "sora",
            VideoRequestTimeoutSeconds = 60,
            VideoPollingIntervalSeconds = 10,
            VideoPollingTimeoutSeconds = 600
        };
    }

    private static HttpResponseMessage JsonResponse(string json)
    {
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
    }

    private sealed class StubHttpMessageHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responseFactory)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return responseFactory(request, cancellationToken);
        }
    }
}
