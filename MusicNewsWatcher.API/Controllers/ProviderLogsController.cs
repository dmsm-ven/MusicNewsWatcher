using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MusicNewsWatcher.API.DataAccess;
using MusicNewsWatcher.Core.Models.Dtos;

namespace MusicNewsWatcher.API.Controllers;

[ApiController]
public sealed class ProviderLogsController(MusicWatcherDbContext db) : ControllerBase
{
    [HttpGet]
    [Route("api/providers/{provider_id}/logs")]
    public async Task<ActionResult<IReadOnlyList<ProviderLogDto>>> GetProviderLogs(
        int provider_id, [FromQuery] int limit = 500, CancellationToken cancellationToken = default)
    {
        bool providerExists = await db.MusicProviders.AsNoTracking()
            .AnyAsync(provider => provider.MusicProviderId == provider_id, cancellationToken);
        if (!providerExists) return NotFound();

        var logs = await db.ProviderLogs.AsNoTracking()
            .Where(log => log.ProviderId == provider_id)
            .OrderByDescending(log => log.TimestampUtc)
            .Take(Math.Clamp(limit, 1, 1000))
            .Select(log => new ProviderLogDto(log.TimestampUtc, log.ProviderId, log.ProviderName,
                log.ArtistName, log.Level, log.Message, log.Uri, log.HttpStatusCode))
            .ToListAsync(cancellationToken);

        return Ok(logs);
    }
}
