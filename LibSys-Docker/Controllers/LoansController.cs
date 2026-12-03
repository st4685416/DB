using System.Security.Claims;
using LibSysWeb.Models;
using LibSysWeb.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LibSysWeb.Controllers;

[Authorize]
[ApiController]
[Route("api/loans")]
public class LoansController : ControllerBase
{
    private readonly LoanService _loanService;
    private readonly DataQueryService _queryService;

    public LoansController(LoanService loanService, DataQueryService queryService)
    {
        _loanService = loanService;
        _queryService = queryService;
    }

    private int? CurrentStaffId =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int id) ? id : null;

    [HttpGet("available-copies")]
    public async Task<IActionResult> GetAvailableCopies([FromQuery] string? search) =>
        Ok(await _queryService.GetAvailableCopiesForIssueAsync(search));

    [HttpGet("eligibility/{readerId:int}")]
    public async Task<IActionResult> CheckEligibility(int readerId) =>
        Ok(await _loanService.CheckIssueEligibilityAsync(readerId));

    [HttpPost("issue")]
    public async Task<IActionResult> IssueBook([FromBody] IssueBookRequest req)
    {
        var res = await _loanService.IssueBookAsync(req.ReaderId, req.BookCopyId, CurrentStaffId);
        return res.IsSuccess
            ? Ok(new { message = res.Message, loanId = res.EntityId })
            : BadRequest(new { message = res.Message });
    }

    [HttpPost("{id:int}/return")]
    public async Task<IActionResult> ReturnBook(int id, [FromBody] ReturnBookRequest req)
    {
        var res = await _loanService.ReturnBookAsync(id, req.NewStateScore, CurrentStaffId);
        return res.IsSuccess ? Ok(new { message = res.Message }) : BadRequest(new { message = res.Message });
    }

    [HttpPost("{id:int}/loss")]
    public async Task<IActionResult> ReportLoss(int id)
    {
        var res = await _loanService.ReportLossAsync(id, CurrentStaffId);
        return res.IsSuccess ? Ok(new { message = res.Message }) : BadRequest(new { message = res.Message });
    }

    [HttpPost("{id:int}/pay")]
    public async Task<IActionResult> PayDebt(int id)
    {
        var res = await _loanService.PayDebtAsync(id, CurrentStaffId);
        return res.IsSuccess ? Ok(new { message = res.Message }) : BadRequest(new { message = res.Message });
    }
}
