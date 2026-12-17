using Microsoft.Extensions.Configuration;

public static class ConfigurationHelper
{
    public static Settings LoadSettings(Action<IConfigurationBuilder>? configureSources = null)
    {
        IConfigurationRoot config = BuildConfiguration(configureSources);
        var settings = config.GetSection("Settings").Get<Settings>() ?? new Settings();
        settings.ValidateChat();
        return settings;
    }

    private static IConfigurationRoot BuildConfiguration(Action<IConfigurationBuilder>? configureSources)
    {
        string environmentName =
            Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
            ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
            ?? "Production";

        IConfigurationBuilder builder = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile($"appsettings.{environmentName}.json", optional: true)
            .AddUserSecrets<OpenAIService>(optional: true)
            .AddEnvironmentVariables();

        configureSources?.Invoke(builder);
        return builder.Build();
    }
}
