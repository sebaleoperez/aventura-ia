namespace aventura_ia.Tests;

public class GameHelperTests
{
    [Fact]
    public void ParseTranslationsResponse_ParsesJsonResponse()
    {
        const string response = """
        {
          "welcome": "Bienvenido",
          "loading": "Cargando...",
          "scenario": "Escenario:",
          "rounds": "Rondas:",
          "choices": "Opciones:",
          "hints": "Pistas:",
          "difficulty": "Dificultad:",
          "graphics": "Graficos:",
          "imageError": "No se pudo generar la imagen.",
          "hintMessage": "Quieres una pista?",
          "noHints": "No quedan pistas."
        }
        """;

        Translations result = GameHelper.ParseTranslationsResponse(response);

        Assert.Equal("Bienvenido", result.Welcome);
        Assert.Equal("Cargando...", result.Loading);
        Assert.Equal("No quedan pistas.", result.NoHints);
    }

    [Fact]
    public void ParseTranslationsResponse_ParsesFencedJsonResponse()
    {
        const string response = """
        ```json
        {
          "welcome": "Bienvenido",
          "loading": "Cargando...",
          "scenario": "Escenario:",
          "rounds": "Rondas:",
          "choices": "Opciones:",
          "hints": "Pistas:",
          "difficulty": "Dificultad:",
          "graphics": "Graficos:",
          "imageError": "No se pudo generar la imagen.",
          "hintMessage": "Quieres una pista?",
          "noHints": "No quedan pistas."
        }
        ```
        """;

        Translations result = GameHelper.ParseTranslationsResponse(response);

        Assert.Equal("Bienvenido", result.Welcome);
        Assert.Equal("No quedan pistas.", result.NoHints);
    }

    [Fact]
    public void ParseTranslationsResponse_RejectsMalformedJson()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => GameHelper.ParseTranslationsResponse("{\"welcome\":")
        );

        Assert.Contains("translation response", exception.Message);
        Assert.NotNull(exception.InnerException);
    }

    [Fact]
    public void ParseTranslationsResponse_RejectsIncompleteJson()
    {
        const string response = """
        {
          "welcome": "Bienvenido",
          "loading": "Cargando...",
          "scenario": "Escenario:"
        }
        """;

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => GameHelper.ParseTranslationsResponse(response)
        );

        Assert.Contains("required", exception.Message);
    }

    [Fact]
    public void ParseRoundResponse_ParsesJsonResponse()
    {
        const string response = """
        {
          "story": "You enter the cave.\n1. Light a torch\n2. Run away",
          "hint": "The dark path needs light.",
          "isGameOver": false
        }
        """;

        GameRoundResponse result = GameHelper.ParseRoundResponse(response);

        Assert.Contains("You enter the cave", result.Story);
        Assert.Equal("The dark path needs light.", result.Hint);
        Assert.False(result.IsGameOver);
    }

    [Fact]
    public void ParseRoundResponse_ParsesFencedJsonResponse()
    {
        const string response = """
        ```JSON
        {
          "story": "You fell into a trap. Game Over",
          "hint": "Choose safer ground.",
          "isGameOver": true
        }
        ```
        """;

        GameRoundResponse result = GameHelper.ParseRoundResponse(response);

        Assert.Equal("You fell into a trap. Game Over", result.Story);
        Assert.Equal("Choose safer ground.", result.Hint);
        Assert.True(result.IsGameOver);
    }

    [Fact]
    public void ParseRoundResponse_RejectsMalformedJson()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => GameHelper.ParseRoundResponse("You fell into a trap. Game Over")
        );

        Assert.Contains("game round response", exception.Message);
        Assert.NotNull(exception.InnerException);
    }

    [Fact]
    public void ParseRoundResponse_RejectsIncompleteJson()
    {
        const string response = """
        {
          "story": "You enter the cave.",
          "isGameOver": false
        }
        """;

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => GameHelper.ParseRoundResponse(response)
        );

        Assert.Contains("story, hint, and isGameOver", exception.Message);
    }
}
