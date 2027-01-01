namespace MusicNewsWatcher.Core.Models.Dtos;

public sealed record ProviderLogDto(
    DateTime TimestampUtc,
    int ProviderId,
    string ProviderName,
    string ArtistName,
    string Level,
    string Message,
    string Uri,
    int? HttpStatusCode);
