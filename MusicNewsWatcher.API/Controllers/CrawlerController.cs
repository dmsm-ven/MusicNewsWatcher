using Microsoft.AspNetCore.Mvc;
using MusicNewsWatcher.API.Services;

namespace MusicNewsWatcher.API.Controllers;

[ApiController]
public sealed class CrawlerController(MusicUpdateManager updateManager) : ControllerBase
{
    [HttpPost]
    [Route("api/crawler/run")]
    public IActionResult RunCrawler()
    {
        return updateManager.TryStartCrawler()
            ? Accepted(new { message = "Переобход запущен." })
            : Conflict(new { message = "Переобход уже выполняется." });
    }

    [HttpGet]
    [Route("api/crawler/status")]
    public IActionResult GetCrawlerStatus()
    {
        return Ok(updateManager.CrawlerInProgress);
    }
}
