using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using MusicNewsWatcher.API.BackgroundServices;
using MusicNewsWatcher.API.Controllers;
using MusicNewsWatcher.API.DataAccess;
using MusicNewsWatcher.API.Models;
using MusicNewsWatcher.API.Services;
using PainvenNotificator;

namespace MusicNewsWatcher.API;

/// <summary>
/// Creates the API application so it can run either as a standalone process
/// or be hosted by the WPF desktop application.
/// </summary>
public static class ApiHost
{
    private const string UserSecretsId = "cac7025c-6db0-4d80-a2b0-7a61c056bb4c";

    public static async Task<WebApplication> BuildAsync(
        string[] args,
        bool useHttpsRedirection = true,
        string? urls = null,
        IConfiguration? configurationOverrides = null)
    {
        // Required before the first Npgsql database operation.
        AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            ContentRootPath = AppContext.BaseDirectory
        });

        builder.Configuration
            .AddJsonFile("api.appsettings.json", optional: false, reloadOnChange: true)
            .AddJsonFile($"api.appsettings.{builder.Environment.EnvironmentName}.json", optional: true, reloadOnChange: true)
            .AddEnvironmentVariables()
            .AddUserSecrets(UserSecretsId);

        // Explicit overrides are applied last so the desktop host can select
        // its local database and share its API access token with the client.
        if (configurationOverrides is not null)
        {
            builder.Configuration.AddConfiguration(configurationOverrides);
        }

        if (!string.IsNullOrWhiteSpace(urls))
        {
            builder.WebHost.UseUrls(urls);
        }

        builder.Services.Configure<CrawlerConfiguration>(
            builder.Configuration.GetSection(nameof(CrawlerConfiguration)));

        builder.Services.AddMusicNewsWatcherApi(builder.Configuration);
        bool telegramNotificationsEnabled =
            builder.Configuration.GetValue("TelegramNotifications:Enabled", true);

        builder.Services.AddTelegramBot(builder.Configuration);
        builder.Services.AddTelegramNotificationsWithGeodata(builder.Configuration, options =>
        {
            options.AppPrefix = "MusicNewsWatcher";
        });

        builder.Services.AddHostedService<CrawlerHostedService>();
        if (telegramNotificationsEnabled)
        {
            builder.Services.AddHostedService<TelegramBotHostedService>();
        }

        builder.Services.AddScoped<AuthorizeMiddleware>();
        // When hosted by the WPF executable, the entry assembly is Desktop rather than API.
        // Explicitly include the API assembly so its attribute-routed controllers are discovered.
        builder.Services.AddControllers()
            .AddApplicationPart(typeof(MusicNewsWatcherController).Assembly);
        builder.Services.AddHttpClient();
        builder.Services.AddHttpLogging(logging =>
        {
            logging.LoggingFields = Microsoft.AspNetCore.HttpLogging.HttpLoggingFields.Response;
        });

        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen();

        builder.Services.AddCors(options =>
        {
            options.AddPolicy("cors",
                policy => policy.AllowAnyOrigin()
                                .AllowAnyMethod()
                                .AllowAnyHeader());
        });

        var app = builder.Build();

        await using (var startupDb = await app.Services
            .GetRequiredService<IDbContextFactory<MusicWatcherDbContext>>()
            .CreateDbContextAsync())
        {
            await startupDb.Database.EnsureCreatedAsync();
            await ProviderLogsSchemaInitializer.InitializeAsync(startupDb);
        }

        if (useHttpsRedirection)
        {
            app.UseHttpsRedirection();
        }

        app.UseCors("cors");
        app.UseMiddleware<AuthorizeMiddleware>();
        app.UseAuthorization();
        app.MapControllers();

        app.Lifetime.ApplicationStarted.Register(() =>
        {
            _ = Task.Run(async () =>
            {
                ILogger logger = app.Services
                    .GetRequiredService<ILoggerFactory>()
                    .CreateLogger(nameof(ApiHost));

                var options = app.Services.GetRequiredService<IOptions<AuthorizeMiddlewareOptions>>().Value;

                logger.LogInformation(
                    "{OptionName}: {OptionValue}",
                    nameof(AuthorizeMiddlewareOptions.AccessTokenRequired),
                    options.AccessTokenRequired);
                logger.LogInformation(
                    "{OptionName}: {OptionValue}",
                    nameof(AuthorizeMiddlewareOptions.IPFilteringEnabled),
                    options.IPFilteringEnabled);

                if (telegramNotificationsEnabled)
                {
                    var notificator = app.Services.GetRequiredService<IApiEventNotificator>();
                    await notificator.Notify("API запущен");
                }
            });
        });

        app.UseSwagger();
        app.UseSwaggerUI();

        return app;
    }
}
