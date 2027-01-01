using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MusicNewsWatcher.API;

namespace MusicNewsWatcher.Desktop.Services;

/// <summary>
/// Runs the local API as part of the desktop application's Generic Host.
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

        api = await ApiHost.BuildAsync(
            [],
            useHttpsRedirection: false,
            urls: url);

        await api.StartAsync(cancellationToken);

        logger.LogInformation("Local API started at {ApiUrl}.", url);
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
