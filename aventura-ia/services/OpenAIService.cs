using Azure;
using Azure.AI.OpenAI;
using OpenAI.Chat;
using OpenAI.Images;
using System.Text.Json;

public class OpenAIService : IAiAdventureService {
    readonly Settings _settings;
    readonly AzureOpenAIClient _client;
    readonly ChatClient _chatClient;
    readonly HttpClient _httpClient;
    ImageClient? _imageClient;
    readonly List<ChatMessage> _messages = new List<ChatMessage>();

    public OpenAIService(Settings settings, HttpClient httpClient) {
        _settings = settings;
        _httpClient = httpClient;

        _client = new AzureOpenAIClient(
            new Uri(_settings.AzureOpenAiEndpoint),
            new AzureKeyCredential(_settings.AzureOpenAiApiKey)
        );

        _chatClient = _client.GetChatClient(_settings.AzureOpenAiDeploymentId);
    }

    public async Task<Uri> GetImageGenerationsAsync(
        string? scenario,
        string? graphics,
        CancellationToken cancellationToken = default) {
        // Get image generation for the first part of the game
        string prompt = "Give me an image of: " + scenario + ". I want the image to follow this type: " + graphics;
        ImageClient imageClient = GetImageClient();
        ImageGenerationOptions options = new()
        {
            Quality = GeneratedImageQuality.High,
            Size = GeneratedImageSize.W1024xH1024,
            Style = GeneratedImageStyle.Vivid,
            ResponseFormat = GeneratedImageFormat.Uri
        };
        using var requestTimeout = CreateLinkedTimeout(
            TimeSpan.FromSeconds(_settings.ImageGenerationTimeoutSeconds),
            cancellationToken);

        try
        {
            GeneratedImage image = await imageClient.GenerateImageAsync(
                prompt,
                options,
                requestTimeout.Token);

            // Image Generations responses provide URLs you can use to retrieve requested images
            return image.ImageUri;
        }
        catch (OperationCanceledException ex) when (
            !cancellationToken.IsCancellationRequested
            && requestTimeout.IsCancellationRequested)
        {
            throw CreateTimeoutException(
                "Image generation",
                _settings.ImageGenerationTimeoutSeconds,
                ex);
        }
    }

    public async Task<string> GetChatCompletionsAsync(
        string? input,
        CancellationToken cancellationToken = default) {
        _settings.ValidateChat();

        var userMessage = new UserChatMessage(input);
        _messages.Add(userMessage);

        try
        {
            ChatCompletion completion = await CompleteChatAsync(_messages, cancellationToken);
            string responseText = completion.Content[0].Text;
            _messages.Add(new AssistantChatMessage(responseText));
            return responseText;
        }
        catch
        {
            _messages.Remove(userMessage);
            throw;
        }
    }

    public async Task<Translations> GetTranslationsAsync(
        string language,
        CancellationToken cancellationToken = default) {
        string initialInput = GameHelper.GetTranslationsInput(language);

        return GameHelper.ParseTranslationsResponse(
            await GetSingleChatCompletionAsync(initialInput, cancellationToken));
    }

    private async Task<string> GetSingleChatCompletionAsync(
        string input,
        CancellationToken cancellationToken)
    {
        _settings.ValidateChat();

        ChatCompletion completion = await CompleteChatAsync(new List<ChatMessage>
        {
            new UserChatMessage(input)
        }, cancellationToken);

        return completion.Content[0].Text;
    }

    private async Task<ChatCompletion> CompleteChatAsync(
        IEnumerable<ChatMessage> messages,
        CancellationToken cancellationToken)
    {
        using var requestTimeout = CreateLinkedTimeout(
            TimeSpan.FromSeconds(_settings.ChatRequestTimeoutSeconds),
            cancellationToken);

        try
        {
            return await _chatClient.CompleteChatAsync(
                messages,
                cancellationToken: requestTimeout.Token);
        }
        catch (OperationCanceledException ex) when (
            !cancellationToken.IsCancellationRequested
            && requestTimeout.IsCancellationRequested)
        {
            throw CreateTimeoutException(
                "Chat completion",
                _settings.ChatRequestTimeoutSeconds,
                ex);
        }
    }

    public async Task<string> GenerateVideoAsync(
        string scenario,
        CancellationToken cancellationToken = default) {
        _settings.ValidateVideo();

        string videoPrompt = $"Create a cinematic video scene of: {scenario}. The scene should be atmospheric, detailed, and immersive, showing the environment and setting in a way that brings the adventure scenario to life.";

        var requestBody = new {
            model = _settings.SoraDeploymentId,
            prompt = videoPrompt,
            height = "1080",
            width = "1920",
            n_seconds = "10",
            n_variants = "1"
        };

        string jsonContent = JsonSerializer.Serialize(requestBody);
        var content = new StringContent(jsonContent, System.Text.Encoding.UTF8, "application/json");
        string apiUrl = $"{_settings.SoraEndpoint.TrimEnd('/')}/openai/v1/video/generations/jobs?api-version=preview";

        using var requestTimeout = CreateLinkedTimeout(
            TimeSpan.FromSeconds(_settings.VideoRequestTimeoutSeconds),
            cancellationToken);
        using var request = new HttpRequestMessage(HttpMethod.Post, apiUrl)
        {
            Content = content
        };
        request.Headers.Add("api-key", _settings.SoraApiKey);

        string responseContent;
        using HttpResponseMessage response = await SendVideoRequestAsync(
            request,
            requestTimeout,
            cancellationToken,
            "submit video generation");
        try
        {
            responseContent = await response.Content.ReadAsStringAsync(requestTimeout.Token);
        }
        catch (OperationCanceledException ex) when (
            !cancellationToken.IsCancellationRequested
            && requestTimeout.IsCancellationRequested)
        {
            throw CreateTimeoutException(
                "Submitting the video generation request",
                _settings.VideoRequestTimeoutSeconds,
                ex);
        }

        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Sora API error ({(int)response.StatusCode} {response.StatusCode}): {responseContent}");
        }

        var jsonResponse = JsonSerializer.Deserialize<JsonElement>(responseContent);

        if (jsonResponse.TryGetProperty("id", out var jobIdProperty)) {
            string jobId = jobIdProperty.GetString() ?? "";
            return _settings.EnableVideoPolling
                ? await WaitForVideoJobAsync(jobId, cancellationToken)
                : jobId;
        }

        return responseContent;
    }

    private async Task<string> WaitForVideoJobAsync(
        string jobId,
        CancellationToken cancellationToken)
    {
        string statusUrl = $"{_settings.SoraEndpoint.TrimEnd('/')}/openai/v1/video/generations/jobs/{jobId}?api-version=preview";
        TimeSpan pollingInterval = TimeSpan.FromSeconds(_settings.VideoPollingIntervalSeconds);
        TimeSpan pollingTimeout = TimeSpan.FromSeconds(_settings.VideoPollingTimeoutSeconds);
        using var pollingCancellation = CreateLinkedTimeout(pollingTimeout, cancellationToken);
        string lastStatus = "unknown";
        string? lastResponse = null;

        try
        {
            while (true)
            {
                await Task.Delay(pollingInterval, pollingCancellation.Token);

                using var requestTimeout = CreateLinkedTimeout(
                    TimeSpan.FromSeconds(_settings.VideoRequestTimeoutSeconds),
                    pollingCancellation.Token);
                using var request = new HttpRequestMessage(HttpMethod.Get, statusUrl);
                request.Headers.Add("api-key", _settings.SoraApiKey);

                using HttpResponseMessage response = await SendVideoRequestAsync(
                    request,
                    requestTimeout,
                    pollingCancellation.Token,
                    "get video generation status");
                string responseContent;
                try
                {
                    responseContent = await response.Content.ReadAsStringAsync(requestTimeout.Token);
                }
                catch (OperationCanceledException ex) when (
                    !pollingCancellation.IsCancellationRequested
                    && requestTimeout.IsCancellationRequested)
                {
                    throw CreateTimeoutException(
                        $"Reading video job '{jobId}' status",
                        _settings.VideoRequestTimeoutSeconds,
                        ex);
                }

                lastResponse = responseContent;

                if (!response.IsSuccessStatusCode)
                {
                    throw new InvalidOperationException(
                        $"Could not get video job status ({(int)response.StatusCode} {response.StatusCode}): {responseContent}");
                }

                JsonElement jsonResponse = JsonSerializer.Deserialize<JsonElement>(responseContent);
                string status = GetVideoJobStatus(jsonResponse);
                lastStatus = status;

                if (IsCompletedVideoStatus(status))
                {
                    string? videoUrl = FindFirstStringProperty(jsonResponse, "url", "uri", "video_url", "download_url");
                    return string.IsNullOrWhiteSpace(videoUrl) ? responseContent : videoUrl;
                }

                if (IsFailedVideoStatus(status))
                {
                    throw new InvalidOperationException($"Video job failed: {responseContent}");
                }
            }
        }
        catch (OperationCanceledException ex) when (
            !cancellationToken.IsCancellationRequested
            && pollingCancellation.IsCancellationRequested)
        {
            string responseDetails = string.IsNullOrWhiteSpace(lastResponse)
                ? "No status response was received."
                : $"Last response: {lastResponse}";

            throw new TimeoutException(
                $"Video job '{jobId}' timed out after {_settings.VideoPollingTimeoutSeconds} seconds while its status was '{lastStatus}'. {responseDetails}",
                ex);
        }
    }

    private async Task<HttpResponseMessage> SendVideoRequestAsync(
        HttpRequestMessage request,
        CancellationTokenSource requestTimeout,
        CancellationToken cancellationToken,
        string operation)
    {
        try
        {
            return await _httpClient.SendAsync(request, requestTimeout.Token);
        }
        catch (OperationCanceledException ex) when (
            !cancellationToken.IsCancellationRequested
            && requestTimeout.IsCancellationRequested)
        {
            throw CreateTimeoutException(
                $"Sora request to {operation}",
                _settings.VideoRequestTimeoutSeconds,
                ex);
        }
    }

    private static string GetVideoJobStatus(JsonElement jsonResponse)
    {
        string? status = FindFirstStringProperty(jsonResponse, "status", "state");
        return string.IsNullOrWhiteSpace(status) ? "unknown" : status;
    }

    private static bool IsCompletedVideoStatus(string status)
    {
        return status.Equals("succeeded", StringComparison.OrdinalIgnoreCase)
            || status.Equals("completed", StringComparison.OrdinalIgnoreCase)
            || status.Equals("success", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsFailedVideoStatus(string status)
    {
        return status.Equals("failed", StringComparison.OrdinalIgnoreCase)
            || status.Equals("cancelled", StringComparison.OrdinalIgnoreCase)
            || status.Equals("canceled", StringComparison.OrdinalIgnoreCase);
    }

    private static string? FindFirstStringProperty(JsonElement element, params string[] propertyNames)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty property in element.EnumerateObject())
            {
                if (property.Value.ValueKind == JsonValueKind.String
                    && propertyNames.Contains(property.Name, StringComparer.OrdinalIgnoreCase))
                {
                    return property.Value.GetString();
                }

                string? nestedValue = FindFirstStringProperty(property.Value, propertyNames);
                if (!string.IsNullOrWhiteSpace(nestedValue))
                {
                    return nestedValue;
                }
            }
        }

        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in element.EnumerateArray())
            {
                string? nestedValue = FindFirstStringProperty(item, propertyNames);
                if (!string.IsNullOrWhiteSpace(nestedValue))
                {
                    return nestedValue;
                }
            }
        }

        return null;
    }

    private ImageClient GetImageClient()
    {
        if (_imageClient != null)
        {
            return _imageClient;
        }

        _settings.ValidateImage();

        var dalleClient = new AzureOpenAIClient(
            new Uri(_settings.DalleEndpoint),
            new AzureKeyCredential(_settings.DalleApiKey)
        );

        _imageClient = dalleClient.GetImageClient(_settings.DalleDeploymentId);
        return _imageClient;
    }

    private static CancellationTokenSource CreateLinkedTimeout(
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        CancellationTokenSource timeoutSource =
            CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);
        return timeoutSource;
    }

    private static TimeoutException CreateTimeoutException(
        string operation,
        int timeoutSeconds,
        Exception innerException)
    {
        return new TimeoutException(
            $"{operation} timed out after {timeoutSeconds} seconds.",
            innerException);
    }
}
