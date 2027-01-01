using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MusicNewsWatcher.API.BackgroundServices;
using MusicNewsWatcher.API.Controllers;
using MusicNewsWatcher.API.DataAccess;
using MusicNewsWatcher.API.Models;
using PainvenNotificator;

namespace MusicNewsWatcher.API;

/// <summary>
/// Creates the API application so it can run either as a standalone process
/// or be hosted by the WPF desktop application.
/// </summary>
public static class ApiHost
{
    public static async Task<WebApplication> BuildAsync(
        string[] args,
        bool useHttpsRedirection = true)
    {
        // Required before the first Npgsql database operation.
        AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

        var builder = WebApplication.CreateBuilder(args);

        builder.Configuration
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
            .AddJsonFile($"appsettings.{builder.Environment.EnvironmentName}.json", optional: true, reloadOnChange: true)
            .AddEnvironmentVariables()
            .AddUserSecrets<ApiHost>();

        builder.Services.Configure<CrawlerConfiguration>(
            builder.Configuration.GetSection(nameof(CrawlerConfiguration)));

        builder.Services.AddMusicNewsWatcherApi(builder.Configuration);
        builder.Services.AddTelegramBot(builder.Configuration);
        builder.Services.AddTelegramNotificationsWithGeodata(builder.Configuration, options =>
        {
            options.AppPrefix = "MusicNewsWatcher";
        });

        builder.Services.AddHostedService<CrawlerHostedService>();
        builder.Services.AddHostedService<TelegramBotHostedService>();

        builder.Services.AddScoped<AuthorizeMiddleware>();
        builder.Services.AddControllers();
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
                ILogger<ApiHost> logger = app.Services.GetRequiredService<ILogger<ApiHost>>();
                var options = app.Services.GetRequiredService<IOptions<AuthorizeMiddlewareOptions>>().Value;

                logger.LogInformation(
                    "{OptionName}: {OptionValue}",
                    nameof(AuthorizeMiddlewareOptions.AccessTokenRequired),
                    options.AccessTokenRequired);
                logger.LogInformation(
                    "{OptionName}: {OptionValue}",
                    nameof(AuthorizeMiddlewareOptions.IPFilteringEnabled),
                    options.IPFilteringEnabled);

                var notificator = app.Services.GetRequiredService<IApiEventNotificator>();
                await notificator.Notify("API запущен");
            });
        });

        app.UseSwagger();
        app.UseSwaggerUI();

        return app;
    }
}
