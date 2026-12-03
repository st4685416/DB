using LibSysWeb.Models;
using LibSysWeb.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LibSysWeb.Controllers;

[Authorize]
[ApiController]
[Route("api/settings")]
public class SettingsController : ControllerBase
{
    private readonly DataQueryService _queryService;
    private readonly ArchiveManager _archiveManager;
    private readonly BookEditService _bookEditService;

    public SettingsController(DataQueryService queryService, ArchiveManager archiveManager, BookEditService bookEditService)
    {
        _queryService = queryService;
        _archiveManager = archiveManager;
        _bookEditService = bookEditService;
    }

    [HttpGet]
    public async Task<IActionResult> GetSettings()
    {
        var s = await _queryService.GetSystemSettingsAsync();
        return s == null ? NotFound() : Ok(s);
    }

    [Authorize(Roles = "admin")]
    [HttpPut]
    public async Task<IActionResult> SaveSettings([FromBody] SystemSettingsDto dto)
    {
        var res = await _queryService.SaveSystemSettingsAsync(dto, User.Identity?.Name ?? "system");
        return res.IsSuccess ? Ok(new { message = res.Message }) : BadRequest(new { message = res.Message });
    }

    [HttpGet("dictionaries/{type}")]
    public async Task<IActionResult> GetDictionary(
        string type,
        [FromQuery] bool archived = false,
        [FromQuery] string? search = null)
    {
        if (type.Equals("authors", StringComparison.OrdinalIgnoreCase))
            return Ok(await _queryService.GetAuthorsDictionaryAsync(archived, search));

        return Ok(await _queryService.GetNamedDictionaryAsync(type, archived, search));
    }

    [Authorize(Roles = "admin")]
    [HttpGet("dictionaries/{type}/{id:int}/impact")]
    public async Task<IActionResult> GetArchiveImpact(string type, int id)
    {
        var impact = type.ToLowerInvariant() switch
        {
            "authors" => await _archiveManager.GetAuthorArchiveImpactAsync(id),
            "publishers" => await _archiveManager.GetPublisherArchiveImpactAsync(id),
            "tags" => await _archiveManager.GetTagArchiveImpactAsync(id),
            "books" => await _archiveManager.GetBookArchiveImpactAsync(id),
            _ => new ArchiveImpact { Message = "Невідомий довідник." }
        };
        return Ok(impact);
    }

    [Authorize(Roles = "admin")]
    [HttpPost("dictionaries/{type}/{id:int}/archive")]
    public async Task<IActionResult> ArchiveEntity(string type, int id, [FromQuery] bool confirmed = false)
    {
        string actor = User.Identity?.Name ?? "system";
        var res = type.ToLowerInvariant() switch
        {
            "authors" => await _archiveManager.ArchiveAuthorAsync(id, confirmed, actor),
            "publishers" => await _archiveManager.ArchivePublisherAsync(id, confirmed, actor),
            "tags" => await _archiveManager.ArchiveTagAsync(id, confirmed, actor),
            "books" => await _archiveManager.ArchiveBookAsync(id, confirmed, actor),
            _ => OperationResult.Failure("Невідомий тип довідника.")
        };
        return res.IsSuccess ? Ok(new { message = res.Message }) : BadRequest(new { message = res.Message });
    }

    [Authorize(Roles = "admin")]
    [HttpGet("dictionaries/{type}/{id:int}/restore-impact")]
    public async Task<IActionResult> GetRestoreImpact(string type, int id) =>
        Ok(await _archiveManager.GetRestoreImpactAsync(type, id));

    [Authorize(Roles = "admin")]
    [HttpPost("dictionaries/{type}/{id:int}/restore")]
    public async Task<IActionResult> RestoreEntity(string type, int id, [FromQuery] bool cascade = false)
    {
        string actor = User.Identity?.Name ?? "system";
        var res = type.ToLowerInvariant() switch
        {
            "authors" => await _archiveManager.RestoreAuthorAsync(id, actor),
            "publishers" => await _archiveManager.RestorePublisherAsync(id, actor),
            "tags" => await _archiveManager.RestoreTagAsync(id, actor),
            "books" => await _archiveManager.RestoreBookAsync(id, cascade, actor),
            _ => OperationResult.Failure("Невідомий тип довідника.")
        };
        return res.IsSuccess ? Ok(new { message = res.Message }) : BadRequest(new { message = res.Message });
    }

    [Authorize(Roles = "admin")]
    [HttpPut("dictionaries/authors/{id:int}")]
    public async Task<IActionResult> UpdateAuthor(int id, [FromBody] CreateAuthorRequest req)
    {
        var res = await _bookEditService.UpdateAuthorAsync(id, req, User.Identity?.Name ?? "system");
        return res.IsSuccess ? Ok(new { message = res.Message, id = res.EntityId }) : BadRequest(new { message = res.Message });
    }

    [Authorize(Roles = "admin")]
    [HttpPut("dictionaries/publishers/{id:int}")]
    public async Task<IActionResult> UpdatePublisher(int id, [FromBody] CreateNamedRequest req)
    {
        var res = await _bookEditService.UpdatePublisherAsync(id, req.Name, User.Identity?.Name ?? "system");
        return res.IsSuccess ? Ok(new { message = res.Message, id = res.EntityId }) : BadRequest(new { message = res.Message });
    }

    [Authorize(Roles = "admin")]
    [HttpPut("dictionaries/tags/{id:int}")]
    public async Task<IActionResult> UpdateTag(int id, [FromBody] CreateNamedRequest req)
    {
        var res = await _bookEditService.UpdateTagAsync(id, req.Name, User.Identity?.Name ?? "system");
        return res.IsSuccess ? Ok(new { message = res.Message, id = res.EntityId }) : BadRequest(new { message = res.Message });
    }
}
