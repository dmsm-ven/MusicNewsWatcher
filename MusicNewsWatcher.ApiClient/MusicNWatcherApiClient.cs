using MusicNewsWatcher.Core.Models.Dtos;
using System.Net.Http.Json;

namespace MusicNewsWatcher.ApiClient;

public class MusicNewsWatcherApiClient
{
    private readonly HttpClient client;
    public MusicNewsWatcherApiClient(HttpClient client)
    {
        this.client = client;
    }

    public async Task<bool> CheckApiStatusAsync()
    {
        try
        {
            using var response = await client.GetAsync("api/status");
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException)
        {
            return false;
        }
        catch (TaskCanceledException)
        {
            return false;
        }
    }
    public async Task<MusicProviderDto[]> GetProvidersAsync(CancellationToken cancellationToken = default)
    {
        var response = await client.GetAsync("api/providers", cancellationToken);
        response.EnsureSuccessStatusCode();
        if (response.StatusCode == System.Net.HttpStatusCode.NoContent)
        {
            return Array.Empty<MusicProviderDto>();
        }
        var providers = await response.Content.ReadFromJsonAsync<MusicProviderDto[]>(cancellationToken: cancellationToken);
        return providers ?? Array.Empty<MusicProviderDto>();
    }
    public async Task<bool> RunCrawlerAsync(CancellationToken cancellationToken = default)
    {
        using var response = await client.PostAsync("api/crawler/run", new StringContent(string.Empty), cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.Conflict) return false;
        response.EnsureSuccessStatusCode();
        return true;
    }
    public async Task<bool> GetCrawlerStatusAsync(CancellationToken cancellationToken = default)
    {
        using var response = await client.GetAsync("api/crawler/status", cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<bool>(cancellationToken: cancellationToken);
    }

    public async Task<ProviderLogDto[]> GetProviderLogsAsync(
        int providerId,
        int limit = 500,
        CancellationToken cancellationToken = default)
    {
        var response = await client.GetAsync($"api/providers/{providerId}/logs?limit={limit}", cancellationToken);
        response.EnsureSuccessStatusCode();
        var logs = await response.Content.ReadFromJsonAsync<ProviderLogDto[]>(cancellationToken: cancellationToken);
        return logs ?? Array.Empty<ProviderLogDto>();
    }

    public async Task<ArtistDto[]> GetProviderArtistsAsync(int providerId, CancellationToken cancellationToken = default)
    {
        var response = await client.GetAsync($"api/providers/{providerId}/artists", cancellationToken);
        response.EnsureSuccessStatusCode();
        if (response.StatusCode == System.Net.HttpStatusCode.NoContent)
        {
            return Array.Empty<ArtistDto>();
        }
        var artists = await response.Content.ReadFromJsonAsync<ArtistDto[]>(cancellationToken: cancellationToken);
        return artists ?? Array.Empty<ArtistDto>();
    }
    public async Task<AlbumDto[]> GetArtistAlbumsAsync(int artistId, CancellationToken cancellationToken = default)
    {
        var response = await client.GetAsync($"api/artists/{artistId}/albums", cancellationToken);
        response.EnsureSuccessStatusCode();
        if (response.StatusCode == System.Net.HttpStatusCode.NoContent)
        {
            return Array.Empty<AlbumDto>();
        }
        var albums = await response.Content.ReadFromJsonAsync<AlbumDto[]>(cancellationToken: cancellationToken);
        return albums ?? Array.Empty<AlbumDto>();
    }
    public async Task<TrackDto[]> GetAlbumTracksAsync(int albumId, int providerId, CancellationToken cancellationToken = default)
    {
        var response = await client.GetAsync($"api/albums/{albumId}/provider/{providerId}", cancellationToken);
        response.EnsureSuccessStatusCode();
        if (response.StatusCode == System.Net.HttpStatusCode.NoContent)
        {
            return Array.Empty<TrackDto>();
        }
        var tracks = await response.Content.ReadFromJsonAsync<TrackDto[]>(cancellationToken: cancellationToken);
        return tracks ?? Array.Empty<TrackDto>();
    }
    public async Task<AlbumDto[]?> CheckUpdatesForArtist(int artistId, CancellationToken cancellationToken = default)
    {
        var response = await client.PostAsync($"api/artists/{artistId}/refresh-albums", new StringContent(""), cancellationToken);
        response.EnsureSuccessStatusCode();
        if (response.StatusCode == System.Net.HttpStatusCode.NoContent || response.StatusCode == System.Net.HttpStatusCode.Accepted)
        {
            return Array.Empty<AlbumDto>();
        }
        AlbumDto[]? newAlbums = await response.Content.ReadFromJsonAsync<AlbumDto[]>(cancellationToken: cancellationToken);
        return newAlbums;
    }
    public async Task<ArtistDto?> UpdateArtist(ArtistDto data, CancellationToken cancellationToken = default)
    {
        var response = await client.PutAsJsonAsync($"api/artists/{data.ArtistId}", data, cancellationToken);
        response.EnsureSuccessStatusCode();
        if (response.StatusCode == System.Net.HttpStatusCode.NoContent)
        {
            return null;
        }
        var artist = await response.Content.ReadFromJsonAsync<ArtistDto?>(cancellationToken: cancellationToken);
        return artist;
    }
    public async Task<ArtistDto?> CreateArtist(CreateArtistDto data, CancellationToken cancellationToken = default)
    {
        var response = await client.PostAsJsonAsync($"api/artists", data, cancellationToken);
        response.EnsureSuccessStatusCode();
        if (response.StatusCode == System.Net.HttpStatusCode.NoContent)
        {
            return null;
        }
        var artist = await response.Content.ReadFromJsonAsync<ArtistDto?>(cancellationToken: cancellationToken);
        return artist;
    }
    public async Task DeleteArtist(int artistId, CancellationToken cancellationToken = default)
    {
        var response = await client.DeleteAsync($"api/artists/{artistId}", cancellationToken);
        response.EnsureSuccessStatusCode();
    }
    public async Task<TrackDownloadHistoryDto[]> GetDownloadHistory(int limit, CancellationToken cancellationToken = default)
    {
        var response = await client.GetAsync($"api/download-history?limit={limit}", cancellationToken);
        response.EnsureSuccessStatusCode();
        if (response.StatusCode == System.Net.HttpStatusCode.NoContent)
        {
            return Array.Empty<TrackDownloadHistoryDto>();
        }
        TrackDownloadHistoryDto[]? items = await response.Content.ReadFromJsonAsync<TrackDownloadHistoryDto[]>(cancellationToken: cancellationToken);
        return items ?? Array.Empty<TrackDownloadHistoryDto>();
    }
    public async Task LogDownloadHistory(TrackDownloadHistoryRequest item)
    {
        using var response = await client.PostAsJsonAsync($"api/download-history", item);
        response.EnsureSuccessStatusCode();
    }
}
