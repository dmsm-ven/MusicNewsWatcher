using System.Diagnostics;
using System.IO;
using System.Net;
using MusicNewsWatcher.API.MusicProviders;
using MusicNewsWatcher.API.MusicProviders.Base;

namespace MusicNewsWatcher.API.Services;

public class CrawlerHttpClientProviderFactory
{
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    private readonly IReadOnlyDictionary<Type, HttpClient> httpClientsMap;

    public CrawlerHttpClientProviderFactory()
    {
        var dic = new Dictionary<Type, HttpClient>();

        var defaultClient = new HttpClient() { Timeout = RequestTimeout };
        defaultClient.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/143.0.0.0 Safari/537.36");
        dic[typeof(BandcampMusicProvider)] = defaultClient;

        var musifyHttpClient = new HttpClient(new HttpClientHandler()
        {
            UseCookies = true,
            CookieContainer = LoadMusifyCookies(),
            AutomaticDecompression = DecompressionMethods.Deflate | DecompressionMethods.GZip
        })
        {
            Timeout = RequestTimeout
        };
        musifyHttpClient.DefaultRequestHeaders.Add("Accept-Language", "en-US,en;q=0.9");
        musifyHttpClient.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/143.0.0.0 Safari/537.36");
        musifyHttpClient.DefaultRequestHeaders.Add("Pragma", "no-cache");
        musifyHttpClient.DefaultRequestHeaders.Add("sec-fetch-dest", "empty");
        musifyHttpClient.DefaultRequestHeaders.Add("sec-fetch-mode", "cors");
        musifyHttpClient.DefaultRequestHeaders.Add("sec-fetch-site", "cross-site");
        musifyHttpClient.DefaultRequestHeaders.Add("sec-fetch-storage-access", "active");
        musifyHttpClient.DefaultRequestHeaders.Add("Origin", "https://musify.club");
        dic[typeof(MusifyMusicProvider)] = musifyHttpClient;

        httpClientsMap = dic;
    }

    private static CookieContainer LoadMusifyCookies()
    {
        var cookieContainer = new CookieContainer();
        var cookiesPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MusicNewsWatcher",
            "Secrets",
            "musify.club_cookies.txt");

        if (!File.Exists(cookiesPath))
        {
            Trace.TraceWarning("Musify cookies file was not found: {0}", cookiesPath);
            return cookieContainer;
        }

        var loadedCookies = 0;
        var skippedCookies = 0;

        foreach (var originalLine in File.ReadLines(cookiesPath))
        {
            if (string.IsNullOrWhiteSpace(originalLine))
            {
                continue;
            }

            var line = originalLine;
            var isHttpOnly = line.StartsWith("#HttpOnly_", StringComparison.OrdinalIgnoreCase);

            if (isHttpOnly)
            {
                line = line["#HttpOnly_".Length..];
            }
            else if (line.StartsWith('#'))
            {
                continue;
            }

            var parts = line.Split('\t');
            if (parts.Length != 7)
            {
                skippedCookies++;
                continue;
            }

            try
            {
                var domain = parts[0];
                var path = parts[2];
                var isSecure = parts[3].Equals("TRUE", StringComparison.OrdinalIgnoreCase);
                var expires = parts[4];
                var name = parts[5];
                var value = parts[6];

                if (string.IsNullOrWhiteSpace(domain) ||
                    string.IsNullOrWhiteSpace(path) ||
                    string.IsNullOrWhiteSpace(name))
                {
                    skippedCookies++;
                    continue;
                }

                var cookie = new Cookie(name, value, path, domain)
                {
                    Secure = isSecure,
                    HttpOnly = isHttpOnly
                };

                if (long.TryParse(expires, out var unixTime) && unixTime > 0)
                {
                    var expiration = DateTimeOffset.FromUnixTimeSeconds(unixTime);
                    if (expiration <= DateTimeOffset.UtcNow)
                    {
                        skippedCookies++;
                        continue;
                    }

                    cookie.Expires = expiration.UtcDateTime;
                }

                cookieContainer.Add(cookie);
                loadedCookies++;
            }
            catch (Exception exception) when (exception is ArgumentException or CookieException or FormatException or ArgumentOutOfRangeException)
            {
                skippedCookies++;
            }
        }

        Trace.TraceInformation(
            "Loaded {0} Musify cookies from local file. Skipped: {1}.",
            loadedCookies,
            skippedCookies);

        if (loadedCookies == 0)
        {
            Trace.TraceWarning("No valid Musify cookies were loaded from: {0}", cookiesPath);
        }

        return cookieContainer;
    }

    public HttpClient GetClientForProvider(MusicProviderBase provider)
    {
        if (httpClientsMap.TryGetValue(provider.GetType(), out var client))
        {
            return client;
        }

        throw new NotSupportedException($"Для провайдера '{provider.Name}' не настроен HttpClient");
    }
}
