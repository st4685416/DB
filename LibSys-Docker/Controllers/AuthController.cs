using System.Security.Claims;
using System.Text.RegularExpressions;
using LibSysWeb.Data;
using LibSysWeb.Models;
using LibSysWeb.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibSysWeb.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly LibraryDbContext _db;

    public AuthController(LibraryDbContext db)
    {
        _db = db;
    }

    [HttpGet("me")]
    public async Task<IActionResult> Me()
    {
        if (User.Identity?.IsAuthenticated != true)
            return Unauthorized(new { message = "Необхідна автентифікація." });

        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int userId))
            return Unauthorized();

        var user = await _db.StaffUsers.FindAsync(userId);
        if (user == null || !user.IsActive)
            return Unauthorized();

        return Ok(new StaffUserDto(
            user.Id,
            user.Username,
            user.FullName,
            user.Role == StaffRole.Admin ? "admin" : "librarian",
            user.LastLoginAt
        ));
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest req)
    {
        string username = (req?.Username ?? string.Empty).Trim();
        string password = req?.Password ?? string.Empty;
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            return BadRequest(new { message = "Введіть логін та пароль." });
        if (username.Length > 50 || password.Length > 100)
            return BadRequest(new { message = "Перевищено допустиму довжину логіна або пароля." });

        var user = await _db.StaffUsers
            .FirstOrDefaultAsync(u => u.Username == username && u.IsActive);

        if (user == null || !PasswordHasher.Verify(password, user.PasswordHash))
            return Unauthorized(new { message = "Неправильний логін або пароль." });

        user.LastLoginAt = DateTime.UtcNow;
        _db.AuditLogs.Add(new AuditLog
        {
            TableName = "staff_users",
            RecordId = user.Id,
            Action = AuditActionType.Update,
            ActorUsername = user.Username,
            Details = $"Успішний вхід користувача {user.FullName} ({user.Role})"
        });
        await _db.SaveChangesAsync();

        string roleStr = user.Role == StaffRole.Admin ? "admin" : "librarian";
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Username),
            new("FullName", user.FullName),
            new(ClaimTypes.Role, roleStr)
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = true });

        return Ok(new StaffUserDto(user.Id, user.Username, user.FullName, roleStr, user.LastLoginAt));
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Ok(new { message = "Вихід виконано." });
    }

    [Authorize(Roles = "admin")]
    [HttpGet("staff")]
    public async Task<IActionResult> GetStaff()
    {
        var list = await _db.StaffUsers
            .OrderBy(u => u.Id)
            .Select(u => new StaffUserDto(
                u.Id,
                u.Username,
                u.FullName,
                u.Role == StaffRole.Admin ? "admin" : "librarian",
                u.LastLoginAt))
            .ToListAsync();
        return Ok(list);
    }

    public record CreateStaffRequest(string Username, string Password, string FullName, string Role);

    [Authorize(Roles = "admin")]
    [HttpPost("staff")]
    public async Task<IActionResult> CreateStaff([FromBody] CreateStaffRequest req)
    {
        string uname = (req?.Username ?? string.Empty).Trim().ToLowerInvariant();
        string fullName = (req?.FullName ?? string.Empty).Trim();
        string password = req?.Password ?? string.Empty;
        string roleInput = (req?.Role ?? string.Empty).Trim().ToLowerInvariant();

        if (string.IsNullOrWhiteSpace(uname) || string.IsNullOrWhiteSpace(password) || string.IsNullOrWhiteSpace(fullName))
            return BadRequest(new { message = "Заповніть усі обов'язкові поля." });
        if (!Regex.IsMatch(uname, @"^[a-zA-Z0-9_.-]{3,50}$"))
            return BadRequest(new { message = "Логін має містити 3–50 символів (латинські літери, цифри, '_', '-', '.')." });
        if (fullName.Length < 2 || fullName.Length > 150 || !CoreExtensions.IsValidPersonName(fullName))
            return BadRequest(new { message = "ПІБ має містити 2–150 символів (літери, пробіли, дефіси та апострофи)." });
        if (password.Length < 6 || password.Length > 100)
            return BadRequest(new { message = "Пароль має містити від 6 до 100 символів." });
        if (roleInput != "admin" && roleInput != "librarian")
            return BadRequest(new { message = "Некоректна роль працівника." });

        if (await _db.StaffUsers.AnyAsync(u => u.Username == uname))
            return Conflict(new { message = "Користувач із таким логіном уже існує." });

        var role = roleInput == "admin" ? StaffRole.Admin : StaffRole.Librarian;
        var staff = new StaffUser
        {
            Username = uname,
            PasswordHash = PasswordHasher.Hash(password),
            FullName = fullName,
            Role = role,
            IsActive = true
        };

        _db.StaffUsers.Add(staff);
        await _db.SaveChangesAsync();

        return Ok(new { message = $"Обліковий запис {staff.Username} створено." });
    }
}
