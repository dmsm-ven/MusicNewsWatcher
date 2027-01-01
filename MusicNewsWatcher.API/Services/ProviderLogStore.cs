using System.Text.Json;
using MusicNewsWatcher.Core.Models.Dtos;

namespace MusicNewsWatcher.API.Services;

/// <summary>
/// Stores provider crawl events in a lightweight JSONL file, avoiding database schema changes.
/// </summary>
public sealed class ProviderLogStore
{
    private const int MaxEntries = 5000;
    private readonly string filePath;
    private readonly SemaphoreSlim gate = new(1, 1);

    public ProviderLogStore(IConfiguration configuration)
    {
        filePath = configuration["ProviderLogs:FilePath"]
            ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MusicNewsWatcher",
                "Logs",
                "provider-logs.jsonl");
    }

    public async Task AppendAsync(ProviderLogDto entry, CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            string? directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var entries = await ReadAllCoreAsync(cancellationToken);
            entries.Add(entry);

            if (entries.Count > MaxEntries)
            {
                entries = entries.Skip(entries.Count - MaxEntries).ToList();
            }

            await File.WriteAllLinesAsync(
                filePath,
                entries.Select(entry => JsonSerializer.Serialize(entry)),
                cancellationToken);
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task<IReadOnlyList<ProviderLogDto>> GetLatestAsync(
        int providerId,
        int limit = 500,
        CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            var entries = await ReadAllCoreAsync(cancellationToken);
            return entries
                .Where(entry => entry.ProviderId == providerId)
                .OrderByDescending(entry => entry.TimestampUtc)
                .Take(Math.Clamp(limit, 1, 1000))
                .ToArray();
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<List<ProviderLogDto>> ReadAllCoreAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(filePath))
        {
            return new List<ProviderLogDto>();
        }

        var entries = new List<ProviderLogDto>();
        foreach (string line in await File.ReadAllLinesAsync(filePath, cancellationToken))
        {
            try
            {
                var entry = JsonSerializer.Deserialize<ProviderLogDto>(line);
                if (entry is not null)
                {
                    entries.Add(entry);
                }
            }
            catch (JsonException)
            {
                // Ignore a malformed line and preserve the remaining log history.
            }
        }

        return entries;
    }
}
