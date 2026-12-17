using Microsoft.Extensions.DependencyInjection;

Settings settings;
MenuConfig menuConfig;
CommandLineOptions options;

try
{
    settings = ConfigurationHelper.LoadSettings();
    menuConfig = MenuConfig.LoadFromFile(
        Path.Combine(AppContext.BaseDirectory, "config", "menu-options.json"));
    options = CommandLineOptions.Parse(args);
}
catch (InvalidOperationException ex)
{
    Console.Error.WriteLine($"Startup failed: {ex.Message}");
    Environment.ExitCode = 1;
    return;
}

var serviceProvider = new ServiceCollection()
    .AddSingleton(settings)
    .AddSingleton<HttpClient>()
    .AddSingleton<IAiAdventureService, OpenAIService>()
    .BuildServiceProvider();

var aiAdventureService = serviceProvider.GetRequiredService<IAiAdventureService>();
var gameRunner = new ConsoleGameRunner(aiAdventureService, menuConfig, options);

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = !cancellation.IsCancellationRequested;
    if (eventArgs.Cancel)
    {
        cancellation.Cancel();
    }
};

await gameRunner.RunAsync(cancellation.Token);
