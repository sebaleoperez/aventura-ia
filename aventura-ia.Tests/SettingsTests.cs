using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.EnvironmentVariables;
using Microsoft.Extensions.Configuration.Json;

namespace aventura_ia.Tests;

public class SettingsTests
{
    [Fact]
    public void LoadSettings_LoadsJsonWithoutLocalSecretsOrEnvironment()
    {
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, """
            {
              "Settings": {
                "AzureOpenAiEndpoint": "https://json.example.com/",
                "AzureOpenAiApiKey": "json-key",
                "AzureOpenAiDeploymentId": "json-deployment"
              }
            }
            """);

            Settings settings = ConfigurationHelper.LoadSettings(builder =>
            {
                builder.Sources.Clear();
                builder.AddJsonFile(path);
            });

            Assert.Equal("https://json.example.com/", settings.AzureOpenAiEndpoint);
            Assert.Equal("json-key", settings.AzureOpenAiApiKey);
            Assert.Equal("json-deployment", settings.AzureOpenAiDeploymentId);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void LoadSettings_UsesDefaultProviderPrecedence()
    {
        Settings settings = ConfigurationHelper.LoadSettings(builder =>
        {
            Assert.Equal(4, builder.Sources.Count);
            Assert.Equal("appsettings.json", Assert.IsType<JsonConfigurationSource>(builder.Sources[0]).Path);
            string environmentName =
                Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
                ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
                ?? "Production";
            Assert.Equal($"appsettings.{environmentName}.json", Assert.IsType<JsonConfigurationSource>(builder.Sources[1]).Path);
            Assert.Equal("secrets.json", Path.GetFileName(Assert.IsType<JsonConfigurationSource>(builder.Sources[2]).Path));
            Assert.IsType<EnvironmentVariablesConfigurationSource>(builder.Sources[3]);

            var layers = new[]
            {
                new Dictionary<string, string?>
                {
                    ["Settings:AzureOpenAiEndpoint"] = "https://base.example.com/",
                    ["Settings:AzureOpenAiApiKey"] = "base-key",
                    ["Settings:AzureOpenAiDeploymentId"] = "base-deployment",
                    ["Settings:ImageGenerationTimeoutSeconds"] = "45"
                },
                new Dictionary<string, string?>
                {
                    ["Settings:AzureOpenAiEndpoint"] = "https://environment-json.example.com/",
                    ["Settings:AzureOpenAiApiKey"] = "environment-json-key"
                },
                new Dictionary<string, string?>
                {
                    ["Settings:AzureOpenAiApiKey"] = "secret-key",
                    ["Settings:AzureOpenAiDeploymentId"] = "secret-deployment"
                },
                new Dictionary<string, string?>
                {
                    ["Settings:AzureOpenAiDeploymentId"] = "environment-deployment"
                }
            };

            for (int i = 0; i < layers.Length; i++)
            {
                builder.Sources[i] = new ConfigurationBuilder().AddInMemoryCollection(layers[i]).Sources[0];
            }
        });

        Assert.Equal("https://environment-json.example.com/", settings.AzureOpenAiEndpoint);
        Assert.Equal("secret-key", settings.AzureOpenAiApiKey);
        Assert.Equal("environment-deployment", settings.AzureOpenAiDeploymentId);
        Assert.Equal(45, settings.ImageGenerationTimeoutSeconds);
    }

    [Fact]
    public void ValidateChat_ThrowsWhenEndpointIsMissing()
    {
        var settings = new Settings
        {
            AzureOpenAiApiKey = "key",
            AzureOpenAiDeploymentId = "deployment"
        };

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(settings.ValidateChat);

        Assert.Contains("Settings:AzureOpenAiEndpoint", exception.Message);
    }

    [Fact]
    public void ValidateChat_ThrowsWhenTimeoutIsInvalid()
    {
        var settings = new Settings
        {
            AzureOpenAiEndpoint = "https://example.openai.azure.com/",
            AzureOpenAiApiKey = "key",
            AzureOpenAiDeploymentId = "chat",
            ChatRequestTimeoutSeconds = 0
        };

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(settings.ValidateChat);

        Assert.Contains("Settings:ChatRequestTimeoutSeconds", exception.Message);
    }

    [Fact]
    public void ValidateImage_ThrowsWhenTimeoutIsInvalid()
    {
        var settings = new Settings
        {
            DalleEndpoint = "https://example.openai.azure.com/",
            DalleApiKey = "key",
            DalleDeploymentId = "image",
            ImageGenerationTimeoutSeconds = 0
        };

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(settings.ValidateImage);

        Assert.Contains("Settings:ImageGenerationTimeoutSeconds", exception.Message);
    }

    [Fact]
    public void ValidateVideo_AcceptsValidSoraSettings()
    {
        var settings = new Settings
        {
            SoraEndpoint = "https://example.openai.azure.com/",
            SoraApiKey = "key",
            SoraDeploymentId = "sora",
            VideoRequestTimeoutSeconds = 60,
            VideoPollingIntervalSeconds = 10,
            VideoPollingTimeoutSeconds = 600
        };

        settings.ValidateVideo();
    }

    [Fact]
    public void ValidateVideo_ThrowsWhenPollingTimeoutIsInvalid()
    {
        var settings = new Settings
        {
            SoraEndpoint = "https://example.openai.azure.com/",
            SoraApiKey = "key",
            SoraDeploymentId = "sora",
            VideoRequestTimeoutSeconds = 60,
            VideoPollingIntervalSeconds = 10,
            VideoPollingTimeoutSeconds = 0
        };

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(settings.ValidateVideo);

        Assert.Contains("Settings:VideoPollingTimeoutSeconds", exception.Message);
    }
}
