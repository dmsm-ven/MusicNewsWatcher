using System.IO;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MusicNewsWatcher.API;

namespace MusicNewsWatcher.Desktop.Services;

/// <summary>
/// Runs the API inside the desktop process and points it to the user's local SQLite database.
/// </summary>
public sealed class LocalApiHostedService(
    IConfiguration configuration,
    ILogger<LocalApiHostedService> logger) : IHostedService
{
    private WebApplication? api;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!configuration.GetValue<bool>("LocalApiHosting:Enabled"))
        {
            logger.LogInformation("Local API hosting is disabled.");
            return;
        }

        string url = configuration["LocalApiHosting:Url"]
            ?? throw new InvalidOperationException("LocalApiHosting:Url is not configured.");

        string accessToken = configuration["ApiConnectionConfiguration:AccessToken"]
            ?? throw new InvalidOperationException("ApiConnectionConfiguration:AccessToken is not configured in Desktop User Secrets.");

        string databaseDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MusicNewsWatcher",
            "Database");

        Directory.CreateDirectory(databaseDirectory);

        string databasePath = Path.Combine(databaseDirectory, "musicnewswatcher.db");

        IConfiguration apiOverrides = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:Provider"] = "Sqlite",
                ["ConnectionStrings:sqlite"] = $"Data Source={databasePath}",
                ["AuthorizeMiddlewareOptions:AccessToken"] = accessToken,
                ["TelegramNotifications:Enabled"] = "false",
                ["ProviderLogs:FilePath"] = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "MusicNewsWatcher",
                    "Logs",
                    "provider-logs.jsonl")
            })
            .Build();

        api = await ApiHost.BuildAsync(
            [],
            useHttpsRedirection: false,
            urls: url,
            configurationOverrides: apiOverrides);

        await api.StartAsync(cancellationToken);

        logger.LogInformation("Local API started at {ApiUrl}.", url);
        logger.LogInformation("Local SQLite database: {DatabasePath}.", databasePath);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (api is null)
        {
            return;
        }

        await api.StopAsync(cancellationToken);
        await api.DisposeAsync();
        api = null;

        logger.LogInformation("Local API stopped.");
    }
}
