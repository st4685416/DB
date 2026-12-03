using LibSysWeb.Models;
using LibSysWeb.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LibSysWeb.Controllers;

[Authorize]
[ApiController]
[Route("api/readers")]
public class ReadersController : ControllerBase
{
    private readonly DataQueryService _queryService;
    private readonly ReaderEditService _readerEditService;
    private readonly LoanService _loanService;

    public ReadersController(
        DataQueryService queryService,
        ReaderEditService readerEditService,
        LoanService loanService)
    {
        _queryService = queryService;
        _readerEditService = readerEditService;
        _loanService = loanService;
    }

    [HttpGet]
    public async Task<IActionResult> GetReaders([FromQuery] string? search, [FromQuery] bool debtorsOnly = false)
    {
        await _loanService.UpdateAllOverdueLoansAsync();
        return Ok(await _queryService.GetReadersAsync(search, debtorsOnly));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetReaderProfile(int id)
    {
        await _loanService.UpdateOverdueLoansForReaderAsync(id);
        var profile = await _queryService.GetReaderProfileAsync(id);
        return profile == null ? NotFound(new { message = "Читача не знайдено." }) : Ok(profile);
    }

    [HttpPost]
    public async Task<IActionResult> CreateReader([FromBody] ReaderSaveRequest req)
    {
        var res = await _readerEditService.SaveReaderAsync(null, req, User.Identity?.Name ?? "system");
        return res.IsSuccess
            ? Ok(new { message = res.Message, id = res.EntityId })
            : BadRequest(new { message = res.Message });
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> UpdateReader(int id, [FromBody] ReaderSaveRequest req)
    {
        var res = await _readerEditService.SaveReaderAsync(id, req, User.Identity?.Name ?? "system");
        return res.IsSuccess
            ? Ok(new { message = res.Message, id = res.EntityId })
            : BadRequest(new { message = res.Message });
    }
}
