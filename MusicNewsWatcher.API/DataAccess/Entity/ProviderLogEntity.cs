namespace MusicNewsWatcher.API.DataAccess.Entity;

public sealed class ProviderLogEntity
{
    public long Id { get; set; }
    public DateTime TimestampUtc { get; set; }
    public int ProviderId { get; set; }
    public string ProviderName { get; set; } = string.Empty;
    public string ArtistName { get; set; } = string.Empty;
    public string Level { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string Uri { get; set; } = string.Empty;
    public int? HttpStatusCode { get; set; }
}
