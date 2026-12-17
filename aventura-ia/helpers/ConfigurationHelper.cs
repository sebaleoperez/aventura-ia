using Microsoft.Extensions.Configuration;
using System.Text.Json;

public static class ConfigurationHelper
{
    public static Settings LoadSettings(string? basePath = null)
    {
        string configurationBasePath = Path.GetFullPath(basePath ?? AppContext.BaseDirectory);
        Settings settings;

        try
        {
            IConfigurationRoot config = BuildConfiguration(configurationBasePath);
            settings = config.GetSection("Settings").Get<Settings>() ?? new Settings();
        }
        catch (Exception ex) when (
            ex is FormatException
            or IOException
            or UnauthorizedAccessException
            or InvalidDataException
            or InvalidOperationException
            or JsonException)
        {
            throw new InvalidOperationException(
                $"Unable to load application configuration from '{configurationBasePath}': {ex.Message} "
                + "Check configuration values and ensure appsettings JSON files are valid and readable.",
                ex);
        }

        try
        {
            settings.ValidateChat();
        }
        catch (InvalidOperationException ex)
        {
            throw new InvalidOperationException(
                $"Invalid application configuration. {ex.Message} "
                + $"Provide the setting in appsettings.json under '{configurationBasePath}', "
                + "through user-secrets, or with environment variables such as "
                + "Settings__AzureOpenAiEndpoint.",
                ex);
        }

        return settings;
    }

    private static IConfigurationRoot BuildConfiguration(string basePath)
    {
        string environmentName =
            Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
            ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
            ?? "Production";

        return new ConfigurationBuilder()
            .SetBasePath(basePath)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile($"appsettings.{environmentName}.json", optional: true)
            .AddUserSecrets<OpenAIService>(optional: true)
            .AddEnvironmentVariables()
            .Build();
    }
}
