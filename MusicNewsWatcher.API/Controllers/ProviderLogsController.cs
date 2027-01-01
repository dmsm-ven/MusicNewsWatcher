using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MusicNewsWatcher.API.DataAccess;
using MusicNewsWatcher.API.Services;
using MusicNewsWatcher.Core.Models.Dtos;

namespace MusicNewsWatcher.API.Controllers;

[ApiController]
public sealed class ProviderLogsController(
    MusicWatcherDbContext db,
    ProviderLogStore logStore) : ControllerBase
{
    [HttpGet]
    [Route("api/providers/{provider_id}/logs")]
    public async Task<ActionResult<IReadOnlyList<ProviderLogDto>>> GetProviderLogs(
        int provider_id,
        [FromQuery] int limit = 500,
        CancellationToken cancellationToken = default)
    {
        bool providerExists = await db.MusicProviders
            .AsNoTracking()
            .AnyAsync(provider => provider.MusicProviderId == provider_id, cancellationToken);

        if (!providerExists)
        {
            return NotFound();
        }

        var logs = await logStore.GetLatestAsync(provider_id, limit, cancellationToken);
        return Ok(logs);
    }
}
