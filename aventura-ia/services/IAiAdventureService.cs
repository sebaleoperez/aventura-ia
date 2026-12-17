public interface IAiAdventureService
{
    Task<Translations> GetTranslationsAsync(string language, CancellationToken cancellationToken = default);
    Task<string> GetChatCompletionsAsync(string? input, CancellationToken cancellationToken = default);
    Task<Uri> GetImageGenerationsAsync(string? scenario, string? graphics, CancellationToken cancellationToken = default);
    Task<string> GenerateVideoAsync(string scenario, CancellationToken cancellationToken = default);
}
