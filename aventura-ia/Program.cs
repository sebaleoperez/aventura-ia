using Microsoft.Extensions.DependencyInjection;

MenuConfig menuConfig = MenuConfig.LoadFromFile("config/menu-options.json");
CommandLineOptions options = CommandLineOptions.Parse(args);

var serviceProvider = new ServiceCollection()
    .AddSingleton(ConfigurationHelper.LoadSettings())
    .AddSingleton<HttpClient>()
    .AddSingleton<IAiAdventureService, OpenAIService>()
    .BuildServiceProvider();

var aiAdventureService = serviceProvider.GetRequiredService<IAiAdventureService>();
var gameRunner = new ConsoleGameRunner(aiAdventureService, menuConfig, options);

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    cancellation.Cancel();
};

await gameRunner.RunAsync(cancellation.Token);
