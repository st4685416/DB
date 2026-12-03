using LibSysWeb.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LibSysWeb.Controllers;

[Authorize]
[ApiController]
[Route("api/journal")]
public class JournalController : ControllerBase
{
    private readonly DataQueryService _queryService;

    public JournalController(DataQueryService queryService)
    {
        _queryService = queryService;
    }

    [HttpGet]
    public async Task<IActionResult> GetJournal([FromQuery] DateOnly? startDate, [FromQuery] DateOnly? endDate)
    {
        var end = endDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var start = startDate ?? end.AddDays(-30);
        if (start > end) (start, end) = (end, start);

        return Ok(await _queryService.GetJournalAsync(start, end));
    }
}
