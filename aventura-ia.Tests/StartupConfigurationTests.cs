namespace aventura_ia.Tests;

[Collection("Startup configuration")]
public sealed class StartupConfigurationTests
{
    [Fact]
    public void LoadSettings_ReadsConfigurationFromProvidedBasePath()
    {
        string basePath = CreateTemporaryDirectory();
        try
        {
            File.WriteAllText(
                Path.Combine(basePath, "appsettings.json"),
                """
                {
                  "Settings": {
                    "AzureOpenAiEndpoint": "https://example.openai.azure.com/",
                    "AzureOpenAiApiKey": "key",
                    "AzureOpenAiDeploymentId": "deployment"
                  }
                }
                """);

            Settings settings = ConfigurationHelper.LoadSettings(basePath);

            Assert.Equal("https://example.openai.azure.com/", settings.AzureOpenAiEndpoint);
            Assert.Equal("key", settings.AzureOpenAiApiKey);
            Assert.Equal("deployment", settings.AzureOpenAiDeploymentId);
        }
        finally
        {
            Directory.Delete(basePath, recursive: true);
        }
    }

    [Fact]
    public void LoadSettings_PreservesEnvironmentOverridePrecedence()
    {
        const string endpointVariable = "Settings__AzureOpenAiEndpoint";
        string? originalEndpoint = Environment.GetEnvironmentVariable(endpointVariable);
        string basePath = CreateTemporaryDirectory();

        try
        {
            File.WriteAllText(
                Path.Combine(basePath, "appsettings.json"),
                """
                {
                  "Settings": {
                    "AzureOpenAiEndpoint": "https://json.openai.azure.com/",
                    "AzureOpenAiApiKey": "key",
                    "AzureOpenAiDeploymentId": "deployment"
                  }
                }
                """);
            Environment.SetEnvironmentVariable(
                endpointVariable,
                "https://environment.openai.azure.com/");

            Settings settings = ConfigurationHelper.LoadSettings(basePath);

            Assert.Equal("https://environment.openai.azure.com/", settings.AzureOpenAiEndpoint);
        }
        finally
        {
            Environment.SetEnvironmentVariable(endpointVariable, originalEndpoint);
            Directory.Delete(basePath, recursive: true);
        }
    }

    [Fact]
    public void LoadSettings_ReportsInvalidJsonFileAndBasePath()
    {
        string basePath = CreateTemporaryDirectory();
        try
        {
            File.WriteAllText(Path.Combine(basePath, "appsettings.json"), "{ invalid");

            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(() => ConfigurationHelper.LoadSettings(basePath));

            Assert.Contains("Unable to load application configuration", exception.Message);
            Assert.Contains(basePath, exception.Message);
            Assert.Contains("valid and readable", exception.Message);
        }
        finally
        {
            Directory.Delete(basePath, recursive: true);
        }
    }

    [Fact]
    public void LoadSettings_ReportsActionableMissingOrInvalidSettingError()
    {
        const string endpointVariable = "Settings__AzureOpenAiEndpoint";
        const string keyVariable = "Settings__AzureOpenAiApiKey";
        const string deploymentVariable = "Settings__AzureOpenAiDeploymentId";
        string? originalEndpoint = Environment.GetEnvironmentVariable(endpointVariable);
        string? originalKey = Environment.GetEnvironmentVariable(keyVariable);
        string? originalDeployment = Environment.GetEnvironmentVariable(deploymentVariable);
        string basePath = CreateTemporaryDirectory();

        try
        {
            Environment.SetEnvironmentVariable(endpointVariable, "not-a-uri");
            Environment.SetEnvironmentVariable(keyVariable, "key");
            Environment.SetEnvironmentVariable(deploymentVariable, "deployment");

            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(() => ConfigurationHelper.LoadSettings(basePath));

            Assert.Contains("Invalid application configuration", exception.Message);
            Assert.Contains("Settings:AzureOpenAiEndpoint", exception.Message);
            Assert.Contains("appsettings.json", exception.Message);
            Assert.Contains("Settings__AzureOpenAiEndpoint", exception.Message);
        }
        finally
        {
            Environment.SetEnvironmentVariable(endpointVariable, originalEndpoint);
            Environment.SetEnvironmentVariable(keyVariable, originalKey);
            Environment.SetEnvironmentVariable(deploymentVariable, originalDeployment);
            Directory.Delete(basePath, recursive: true);
        }
    }

    [Fact]
    public void LoadFromFile_ReportsMissingMenuConfiguration()
    {
        string basePath = CreateTemporaryDirectory();
        try
        {
            string filePath = Path.Combine(basePath, "config", "menu-options.json");

            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(() => MenuConfig.LoadFromFile(filePath));

            Assert.Contains("Menu configuration file not found", exception.Message);
            Assert.Contains(filePath, exception.Message);
            Assert.Contains("Restore config/menu-options.json", exception.Message);
        }
        finally
        {
            Directory.Delete(basePath, recursive: true);
        }
    }

    [Fact]
    public void LoadFromFile_ReportsInvalidMenuSections()
    {
        string basePath = CreateTemporaryDirectory();
        try
        {
            string filePath = Path.Combine(basePath, "menu-options.json");
            File.WriteAllText(filePath, """{"rounds":{}}""");

            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(() => MenuConfig.LoadFromFile(filePath));

            Assert.Contains("Invalid menu configuration", exception.Message);
            Assert.Contains("rounds", exception.Message);
            Assert.Contains("Fix the JSON", exception.Message);
        }
        finally
        {
            Directory.Delete(basePath, recursive: true);
        }
    }

    [Fact]
    public void LoadFromFile_LoadsValidMenuConfiguration()
    {
        string basePath = CreateTemporaryDirectory();
        try
        {
            string filePath = Path.Combine(basePath, "menu-options.json");
            File.WriteAllText(
                filePath,
                """
                {
                  "rounds": { "One round": 1 },
                  "choices": { "Two choices": 2 },
                  "hints": { "No hints": 0 },
                  "difficulty": { "Easy": "easy" },
                  "graphics": { "Text": "text" }
                }
                """);

            MenuConfig config = MenuConfig.LoadFromFile(filePath);

            Assert.Equal(1, config.Rounds["One round"]);
            Assert.Equal("easy", config.Difficulty["Easy"]);
        }
        finally
        {
            Directory.Delete(basePath, recursive: true);
        }
    }

    private static string CreateTemporaryDirectory()
    {
        string path = Path.Combine(Path.GetTempPath(), $"aventura-ia-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }
}

[CollectionDefinition("Startup configuration", DisableParallelization = true)]
public sealed class StartupConfigurationCollection;
