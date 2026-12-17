using Microsoft.Extensions.Configuration;
using System.Text.Json;

public static class ConfigurationHelper
{
    public static Settings LoadSettings()
    {
        return LoadSettings(AppContext.BaseDirectory, configureSources: null);
    }

    public static Settings LoadSettings(string? basePath)
    {
        return LoadSettings(basePath, configureSources: null);
    }

    public static Settings LoadSettings(Action<IConfigurationBuilder>? configureSources)
    {
        return LoadSettings(AppContext.BaseDirectory, configureSources);
    }

    private static Settings LoadSettings(
        string? basePath,
        Action<IConfigurationBuilder>? configureSources)
    {
        string configurationBasePath = Path.GetFullPath(basePath ?? AppContext.BaseDirectory);
        Settings settings;

        try
        {
            IConfigurationRoot config = BuildConfiguration(configurationBasePath, configureSources);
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

    private static IConfigurationRoot BuildConfiguration(
        string basePath,
        Action<IConfigurationBuilder>? configureSources)
    {
        string environmentName =
            Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
            ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
            ?? "Production";

        IConfigurationBuilder builder = new ConfigurationBuilder()
            .SetBasePath(basePath)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile($"appsettings.{environmentName}.json", optional: true)
            .AddUserSecrets<OpenAIService>(optional: true)
            .AddEnvironmentVariables();

        configureSources?.Invoke(builder);
        return builder.Build();
    }
}
