using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MusicNewsWatcher.API.DataAccess;
using MusicNewsWatcher.API.Models;
using MusicNewsWatcher.API.MusicProviders;
using MusicNewsWatcher.API.MusicProviders.Base;
using MusicNewsWatcher.API.Services;
using MusicNewsWatcher.Core;
using MusicNewsWatcher.TelegramBot;
using MusicNewsWatcher.TelegramBot.MessageFormatters;
using System.Diagnostics;
using System.Net;
using Telegram.Bot;

namespace MusicNewsWatcher.API;

public static class DependencyInjectionExtensions
{
    public static IServiceCollection AddTelegramBot(this IServiceCollection services, IConfiguration configuration)
    {

        services.AddSingleton<IMusicNewsMessageFormatter, MusicNewsHtmlMessageFormatter>();
        services.AddSingleton<IReadOnlyDictionary<TelegramBotCommand, Func<Task<string>>>>((x) =>
        {
            // Все эти сервисы singleton, поэтому отдельный scope (который к тому же нигде не освобождался) не нужен
            IMusicNewsMessageFormatter formatter = x.GetRequiredService<IMusicNewsMessageFormatter>();
            var updateManager = x.GetRequiredService<MusicUpdateManager>();
            var dbFactory = x.GetRequiredService<IDbContextFactory<MusicWatcherDbContext>>();
            var optionsMonitor = x.GetRequiredService<IOptionsMonitor<CrawlerConfiguration>>();

            var handlers = new Dictionary<TelegramBotCommand, Func<Task<string>>>()
            {
                [TelegramBotCommand.ExecuteForceUpdate] = async () =>
                {
                    if (!updateManager.CrawlerInProgress)
                    {
                        var sw = Stopwatch.StartNew();
                        await updateManager.RunCrawler();
                        return $"Переобход выполнен за {(int)sw.Elapsed.TotalSeconds} секунд";
                    }
                    return "Переообход сейчас в процессе выполнения";
                },
                [TelegramBotCommand.ShowLastUpdate] = () =>
                {
                    if (updateManager.CrawlerInProgress)
                    {
                        return Task.FromResult("Переобход сейчас в процессе выполнения");
                    }

                    string lastExecDt = updateManager.LastUpdate.ToRussianLocalTime();
                    int elapsedMinutes = (int)(DateTime.UtcNow - updateManager.LastUpdate).TotalMinutes;
                    int nextExecInMinutes = Math.Max((int)optionsMonitor.CurrentValue.CheckInterval.TotalMinutes - elapsedMinutes, 0);

                    string msg = $"Последний перееобход был {lastExecDt} ({elapsedMinutes} мин. назад). Следующий запуск через: {nextExecInMinutes} мин.";
                    return Task.FromResult(msg);
                },
                [TelegramBotCommand.ShowTrackedArtists] = async () =>
                {
                    using var db = dbFactory.CreateDbContext();

                    //получаем список вида Провайдер -> Список отслеживаемых исполнителей
                    var dbData = await db.MusicProviders
                        .AsNoTracking()
                        .Include(x => x.Artists)
                        .Select(i => new
                        {
                            ProviderName = i.Name,
                            ArtistNames = i.Artists.Select(a => a.Name).ToArray()
                        })
                        .ToArrayAsync();

                    string message = formatter.BuildTrackedArtistsListMessage(dbData.ToDictionary(i => i.ProviderName, i => i.ArtistNames));
                    return message;
                },
                [TelegramBotCommand.ShowLastParsedAlbums] = async () =>
                {
                    using var db = dbFactory.CreateDbContext();
                    var artistNames = await db.Artists
                        .AsNoTracking()
                        .ToDictionaryAsync(i => i.ArtistId, i => i.Name);

                    var dbData = (await db.Albums
                    .AsNoTracking()
                    .OrderByDescending(album => album.AlbumId)
                    .Take(10)
                    .ToArrayAsync())
                    .Select(i => new LastParsedAlbumInfo()
                    {
                        AlbumName = i.Title,
                        ArtistName = artistNames[i.ArtistId],
                        CreatedAt = i.Created,
                        Uri = i.Uri
                    })
                    .ToArray();

                    string message = formatter.BuilderLastAlbumsMessage(dbData);
                    return message;
                }
            };

            return handlers;
        });
        services.AddSingleton<MusicWatcherTelegramBotClient>(x =>
        {
            var options = configuration
                .GetSection(nameof(MusicWatcherTelegramBotConfiguration))
                .Get<MusicWatcherTelegramBotConfiguration>() ?? throw new ArgumentNullException("Ошибка конфигурации TG бота");

            // Прокси используется только если он задан в конфигурации. HttpClient обязательно передаётся в TelegramBotClient,
            // иначе настройки прокси никак не применяются.
            HttpClient? httpClient = null;
            var proxySettings = options.ProxySettings;
            if (!string.IsNullOrWhiteSpace(proxySettings.Host))
            {
                var proxy = new WebProxy(proxySettings.Host, proxySettings.Port);
                if (!string.IsNullOrWhiteSpace(proxySettings.Login))
                {
                    proxy.Credentials = new NetworkCredential(proxySettings.Login, proxySettings.Password);
                }

                httpClient = new HttpClient(new HttpClientHandler
                {
                    Proxy = proxy,
                    UseProxy = true
                });
            }

            var routeHandlers = x.GetRequiredService<IReadOnlyDictionary<TelegramBotCommand, Func<Task<string>>>>();
            var client = new TelegramBotClient(options.ApiKey, httpClient);
            var logger = x.GetRequiredService<ILogger<MusicWatcherTelegramBotClient>>();

            return new MusicWatcherTelegramBotClient(client, logger, options, routeHandlers);
        });

        return services;
    }
    public static IServiceCollection AddMusicNewsWatcherApi(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<AuthorizeMiddlewareOptions>(configuration.GetSection(nameof(AuthorizeMiddlewareOptions)));

        // Keep PostgreSQL as the default for the standalone API/VPS deployment.
        // SQLite can be selected explicitly for the local desktop deployment.
        string databaseProvider = configuration["Database:Provider"] ?? "PostgreSql";

        services.AddDbContextFactory<MusicWatcherDbContext>(options =>
        {
            switch (databaseProvider.Trim().ToLowerInvariant())
            {
                case "postgres":
                case "postgresql":
                    string? postgresConnectionString = configuration.GetConnectionString("default");
                    if (string.IsNullOrWhiteSpace(postgresConnectionString))
                    {
                        throw new InvalidOperationException(
                            "ConnectionStrings:default must be configured when Database:Provider is PostgreSql.");
                    }

                    options.UseNpgsql(postgresConnectionString);
                    break;

                case "sqlite":
                    string? sqliteConnectionString = configuration.GetConnectionString("sqlite");
                    if (string.IsNullOrWhiteSpace(sqliteConnectionString))
                    {
                        throw new InvalidOperationException(
                            "ConnectionStrings:sqlite must be configured when Database:Provider is Sqlite.");
                    }

                    options.UseSqlite(sqliteConnectionString);
                    break;

                default:
                    throw new InvalidOperationException(
                        $"Unsupported database provider '{databaseProvider}'. Supported values: PostgreSql, Sqlite.");
            }
        });

        services.AddHttpClient();
        services.AddSingleton<CrawlerHttpClientProviderFactory>();
        services.AddSingleton<MusicNewsCrawler>();
        services.AddSingleton<MusicUpdateManager>();
        services.AddSingleton<MusicProviderBase, MusifyMusicProvider>();
        //services.AddSingleton<MusicProviderBase, BandcampMusicProvider>();

        return services;
    }
}
