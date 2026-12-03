using System.Text;
using LibSysWeb.Models;
using LibSysWeb.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LibSysWeb.Controllers;

[Authorize(Roles = "admin")]
[ApiController]
[Route("api/admin")]
public class AdminDbController : ControllerBase
{
    private readonly AdminDbService _adminDb;

    public AdminDbController(AdminDbService adminDb)
    {
        _adminDb = adminDb;
    }

    [HttpGet("overview")]
    public async Task<IActionResult> GetOverview() =>
        Ok(await _adminDb.GetOverviewAsync());

    [HttpPost("query")]
    public async Task<IActionResult> RunQuery([FromBody] SqlQueryRequest req)
    {
        var (ok, err, data) = await _adminDb.ExecuteReadOnlySqlAsync(req.Sql);
        return ok ? Ok(data) : BadRequest(new { message = err });
    }

    [HttpGet("backup")]
    public async Task<IActionResult> DownloadBackup()
    {
        var sql = await _adminDb.GenerateSqlBackupAsync();
        var bytes = Encoding.UTF8.GetBytes(sql);
        string filename = $"libsys_backup_{DateTime.UtcNow:yyyyMMdd_HHmmss}.sql";
        return File(bytes, "application/sql", filename);
    }
}
