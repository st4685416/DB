using LibSysWeb.Models;
using LibSysWeb.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LibSysWeb.Controllers;

[Authorize]
[ApiController]
[Route("api")]
public class BooksController : ControllerBase
{
    private readonly DataQueryService _queryService;
    private readonly BookEditService _bookEditService;

    public BooksController(DataQueryService queryService, BookEditService bookEditService)
    {
        _queryService = queryService;
        _bookEditService = bookEditService;
    }

    [HttpGet("dashboard")]
    public async Task<IActionResult> GetDashboard() =>
        Ok(await _queryService.GetDashboardSummaryAsync());

    [HttpGet("catalog")]
    public async Task<IActionResult> GetCatalog(
        [FromQuery] string? search,
        [FromQuery] CatalogSortOption sort = CatalogSortOption.TitleAsc,
        [FromQuery] string? authorIds = null,
        [FromQuery] string? publisherIds = null,
        [FromQuery] string? years = null,
        [FromQuery] string? tagIds = null,
        [FromQuery] bool archived = false)
    {
        static HashSet<int> ParseIds(string? csv)
        {
            var set = new HashSet<int>();
            if (string.IsNullOrWhiteSpace(csv)) return set;
            foreach (var part in csv.Split(',', StringSplitOptions.RemoveEmptyEntries))
                if (int.TryParse(part.Trim(), out int id))
                    set.Add(id);
            return set;
        }

        var items = await _queryService.GetCatalogAsync(
            search, sort,
            ParseIds(authorIds), ParseIds(publisherIds), ParseIds(years), ParseIds(tagIds),
            archived);

        return Ok(items);
    }

    [HttpGet("catalog/filters")]
    public async Task<IActionResult> GetFilters() =>
        Ok(await _queryService.GetCatalogFiltersAsync());

    [HttpGet("books/{id:int}")]
    public async Task<IActionResult> GetBook(int id)
    {
        var book = await _queryService.GetBookDetailsAsync(id);
        return book == null ? NotFound(new { message = "Книгу не знайдено." }) : Ok(book);
    }

    [AllowAnonymous]
    [HttpGet("books/{id:int}/cover")]
    public async Task<IActionResult> GetBookCover(int id)
    {
        var cover = await _queryService.GetBookCoverAsync(id);
        if (cover == null || cover.Value.Bytes == null)
            return NotFound();

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(cover.Value.Bytes, cover.Value.Mime);
    }

    [HttpPost("books")]
    public async Task<IActionResult> CreateBook([FromBody] BookSaveRequest req)
    {
        var res = await _bookEditService.SaveBookAsync(null, req, User.Identity?.Name ?? "system");
        return res.IsSuccess
            ? Ok(new { message = res.Message, id = res.EntityId })
            : BadRequest(new { message = res.Message });
    }

    [HttpPut("books/{id:int}")]
    public async Task<IActionResult> UpdateBook(int id, [FromBody] BookSaveRequest req)
    {
        var res = await _bookEditService.SaveBookAsync(id, req, User.Identity?.Name ?? "system");
        return res.IsSuccess
            ? Ok(new { message = res.Message, id = res.EntityId })
            : BadRequest(new { message = res.Message });
    }

    [HttpPost("books/{id:int}/copies")]
    public async Task<IActionResult> AddBookCopies(int id, [FromBody] AddCopiesRequest req)
    {
        var res = await _bookEditService.AddBookCopiesAsync(id, req, User.Identity?.Name ?? "system");
        return res.IsSuccess ? Ok(new { message = res.Message }) : BadRequest(new { message = res.Message });
    }

    [HttpPost("dictionaries/publishers")]
    public async Task<IActionResult> AddPublisher([FromBody] CreateNamedRequest req)
    {
        var res = await _bookEditService.AddPublisherAsync(req.Name, User.Identity?.Name ?? "system");
        return res.IsSuccess
            ? Ok(new { message = res.Message, id = res.EntityId })
            : BadRequest(new { message = res.Message });
    }

    [HttpPost("dictionaries/authors")]
    public async Task<IActionResult> AddAuthor([FromBody] CreateAuthorRequest req)
    {
        var res = await _bookEditService.AddAuthorAsync(req, User.Identity?.Name ?? "system");
        return res.IsSuccess
            ? Ok(new { message = res.Message, id = res.EntityId })
            : BadRequest(new { message = res.Message });
    }

    [HttpPost("dictionaries/tags")]
    public async Task<IActionResult> AddTag([FromBody] CreateNamedRequest req)
    {
        var res = await _bookEditService.AddTagAsync(req.Name, User.Identity?.Name ?? "system");
        return res.IsSuccess
            ? Ok(new { message = res.Message, id = res.EntityId })
            : BadRequest(new { message = res.Message });
    }
}
