using System.Text.Json;

public class Translations {
    public required string Welcome { get; set; }
    public required string Loading { get; set; }
    public required string Scenario { get; set; }
    public required string Rounds { get; set; }
    public required string Choices { get; set; }
    public required string Hints { get; set; }
    public required string Difficulty { get; set; }
    public required string Graphics { get; set; }
    public required string ImageError { get; set; }
    public required string HintMessage { get; set; }
    public required string NoHints { get; set; }

}

public sealed class GameRoundResponse
{
    public string Story { get; init; } = string.Empty;
    public string Hint { get; init; } = string.Empty;
    public bool IsGameOver { get; init; }
}

public static class GameHelper {
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static string GetTranslationsInput(string language) {
        return @$"Translate the UI text values to {language}.
        Always respond only with a valid JSON object. Do not include markdown, code fences,
        comments, or extra text outside the JSON. Every property is required, every value
        must be a non-empty string, and the required keys must be:
        {{
          ""welcome"": ""Welcome to the election game!"",
          ""loading"": ""Loading..."",
          ""scenario"": ""Introduce the scenario in which you want the game to take place:"",
          ""rounds"": ""Introduce the number of rounds:"",
          ""choices"": ""Introduce the number of choices per round:"",
          ""hints"": ""How many available hints ?"",
          ""difficulty"": ""Introduce the desired difficulty (easy, medium, hard, etc):"",
          ""graphics"": ""Choose the desired type of graphics (illustration, realistic, 8 bit, etc):"",
          ""imageError"": ""The required image could not be generated."",
          ""hintMessage"": ""Do you want a hint? If so, type 4. If not, type the option you want to choose:"",
          ""noHints"": ""No hints remaining. Write the option you want to choose:""
        }}";
    }

    public static Translations ParseTranslationsResponse(string response) {
        string json = NormalizeJsonResponse(response, "translation");

        try
        {
            var translations = JsonSerializer.Deserialize<Translations>(
                json,
                JsonOptions
            );

            if (translations == null)
            {
                throw new InvalidOperationException("The translation response must be a JSON object.");
            }

            if (!HasAllTranslations(translations))
            {
                throw new InvalidOperationException(
                    "The translation response is incomplete; all required values must be non-empty strings."
                );
            }

            return translations;
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException(
                "The translation response must be valid JSON with all required string fields.",
                exception
            );
        }
    }

    public static string GetGameDescription(Game game) {
        return $@"Create the entire game in {game.Language}, with {game.Rounds} 
        rounds where each round consists of making a choice. Choose correctly to 
        advance to the next round; choose incorrectly, and you lose. 
        The game is set in a scenario described as {game.Scenario}. 
        Each round presents {game.Choices} options: one correct choice that allows 
        me to advance (or win if it's the final round), and the others are incorrect, 
        leading to a loss. The difficulty of distinguishing the correct answer should 
        be {game.Difficulty}. In your next response, introduce the scenario and 
        describe the situation. After two line breaks, list the {game.Choices} 
        options. I will then choose an option, and you will tell me if I won or lost.

        Always respond only with a valid JSON object. Do not include markdown, code fences,
        comments, or extra text outside the JSON. All fields are required, story and hint
        must be non-empty strings, and isGameOver must be a JSON boolean. Use this shape:
        {{
          ""story"": ""Narrative text and the available options for the player."",
          ""hint"": ""A strong hint to help avoid a wrong choice."",
          ""isGameOver"": false
        }}

        Set isGameOver to true only when my choice is incorrect and I lose.";
    }

    public static GameRoundResponse ParseRoundResponse(string response) {
        string json = NormalizeJsonResponse(response, "game round");

        try
        {
            var parsedResponse = JsonSerializer.Deserialize<GameRoundResponseContract>(
                json,
                JsonOptions
            );

            if (parsedResponse == null)
            {
                throw new InvalidOperationException("The game round response must be a JSON object.");
            }

            if (string.IsNullOrWhiteSpace(parsedResponse.Story)
                || string.IsNullOrWhiteSpace(parsedResponse.Hint)
                || parsedResponse.IsGameOver == null)
            {
                throw new InvalidOperationException(
                    "The game round response is incomplete; story, hint, and isGameOver are required."
                );
            }

            return new GameRoundResponse
            {
                Story = parsedResponse.Story,
                Hint = parsedResponse.Hint,
                IsGameOver = parsedResponse.IsGameOver.Value
            };
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException(
                "The game round response must be valid JSON with story, hint, and isGameOver fields of the correct types.",
                exception
            );
        }
    }

    private static string NormalizeJsonResponse(string response, string responseName)
    {
        if (string.IsNullOrWhiteSpace(response))
        {
            throw new InvalidOperationException($"The {responseName} response was empty.");
        }

        string trimmed = response.Trim();
        if (!trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            return trimmed;
        }

        int openingLineEnd = trimmed.IndexOf('\n');
        if (openingLineEnd < 0)
        {
            throw new InvalidOperationException(
                $"The {responseName} response contained an invalid Markdown code fence."
            );
        }

        string openingFence = trimmed[..openingLineEnd].Trim();
        if (!openingFence.Equals("```", StringComparison.Ordinal)
            && !openingFence.Equals("```json", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"The {responseName} response must use a JSON Markdown code fence."
            );
        }

        string fencedContent = trimmed[(openingLineEnd + 1)..].TrimEnd();
        if (!fencedContent.EndsWith("```", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"The {responseName} response contained an unclosed Markdown code fence."
            );
        }

        string json = fencedContent[..^3].Trim();
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidOperationException($"The {responseName} response was empty.");
        }

        return json;
    }

    private sealed class GameRoundResponseContract
    {
        public string? Story { get; init; }
        public string? Hint { get; init; }
        public bool? IsGameOver { get; init; }
    }

    private static bool HasAllTranslations(Translations translations)
    {
        return !string.IsNullOrWhiteSpace(translations.Welcome)
            && !string.IsNullOrWhiteSpace(translations.Loading)
            && !string.IsNullOrWhiteSpace(translations.Scenario)
            && !string.IsNullOrWhiteSpace(translations.Rounds)
            && !string.IsNullOrWhiteSpace(translations.Choices)
            && !string.IsNullOrWhiteSpace(translations.Hints)
            && !string.IsNullOrWhiteSpace(translations.Difficulty)
            && !string.IsNullOrWhiteSpace(translations.Graphics)
            && !string.IsNullOrWhiteSpace(translations.ImageError)
            && !string.IsNullOrWhiteSpace(translations.HintMessage)
            && !string.IsNullOrWhiteSpace(translations.NoHints);
    }
}
