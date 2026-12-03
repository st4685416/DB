using LibSysWeb.Models;
using LibSysWeb.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LibSysWeb.Controllers;

[Authorize]
[ApiController]
[Route("api/inventory")]
public class InventoryController : ControllerBase
{
    private readonly DataQueryService _queryService;
    private readonly LoanService _loanService;

    public InventoryController(DataQueryService queryService, LoanService loanService)
    {
        _queryService = queryService;
        _loanService = loanService;
    }

    [HttpGet]
    public async Task<IActionResult> GetInventory(
        [FromQuery] string? search,
        [FromQuery] InventorySortOption sort = InventorySortOption.StateWorst,
        [FromQuery] bool available = true,
        [FromQuery] bool loaned = true,
        [FromQuery] bool lost = false,
        [FromQuery] bool writtenOff = false)
    {
        var items = await _queryService.GetInventoryAsync(search, sort, available, loaned, lost, writtenOff);
        return Ok(items);
    }

    [HttpPost("{copyId:int}/write-off")]
    public async Task<IActionResult> WriteOff(int copyId)
    {
        var res = await _loanService.WriteOffCopyAsync(copyId, User.Identity?.Name ?? "system");
        return res.IsSuccess ? Ok(new { message = res.Message }) : BadRequest(new { message = res.Message });
    }
}
