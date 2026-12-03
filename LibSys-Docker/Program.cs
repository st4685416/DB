using LibSysWeb.Data;
using LibSysWeb.Models;
using LibSysWeb.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? Environment.GetEnvironmentVariable("DATABASE_URL")
    ?? throw new InvalidOperationException("Set ConnectionStrings__DefaultConnection or DATABASE_URL.");

var dataSourceBuilder = new NpgsqlDataSourceBuilder(connectionString);
dataSourceBuilder.MapEnum<BookCopyStatus>("book_copy_status");
dataSourceBuilder.MapEnum<StaffRole>("staff_role");
dataSourceBuilder.MapEnum<AuditActionType>("audit_action_type");
var dataSource = dataSourceBuilder.Build();

builder.Services.AddSingleton(dataSource);
builder.Services.AddDbContext<LibraryDbContext>(options =>
    options.UseNpgsql(dataSource, npgsqlOptions =>
    {
        npgsqlOptions.MapEnum<BookCopyStatus>("book_copy_status");
        npgsqlOptions.MapEnum<StaffRole>("staff_role");
        npgsqlOptions.MapEnum<AuditActionType>("audit_action_type");
    }));

builder.Services.AddScoped<DataQueryService>();
builder.Services.AddScoped<LoanService>();
builder.Services.AddScoped<BookEditService>();
builder.Services.AddScoped<ReaderEditService>();
builder.Services.AddScoped<ArchiveManager>();
builder.Services.AddScoped<AdminDbService>();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "LibSys.Session";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = TimeSpan.FromHours(12);
        options.Events.OnRedirectToLogin = ctx =>
        {
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        };
        options.Events.OnRedirectToAccessDenied = ctx =>
        {
            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = context =>
        {
            return new Microsoft.AspNetCore.Mvc.BadRequestObjectResult(new
            {
                message = "Некоректні вхідні дані. Перевірте формат заповнених полів."
            });
        };
    });

var app = builder.Build();

// Ініціалізація цілісності стартових даних та векторних обкладинок при запуску
using (var scope = app.Services.CreateScope())
{
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();

    for (int attempt = 1; attempt <= 8; attempt++)
    {
        try
        {
            await CoverSeederService.EnsureSeedIntegrityAsync(db);
            logger.LogInformation("Підключення до PostgreSQL та перевірка початкових даних успішні.");
            break;
        }
        catch (Exception ex) when (attempt < 8)
        {
            logger.LogWarning(ex, "Очікування готовності PostgreSQL (спроба {Attempt}/8)...", attempt);
            await Task.Delay(TimeSpan.FromSeconds(2));
        }
    }
}

app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        ctx.Context.Response.Headers.CacheControl = "no-cache, must-revalidate";
    }
});

app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", async (NpgsqlDataSource ds, CancellationToken ct) =>
{
    using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
    cts.CancelAfter(TimeSpan.FromSeconds(2));

    var checkTask = Task.Run(async () =>
    {
        await using var conn = await ds.OpenConnectionAsync(cts.Token);
        await using var cmd = new NpgsqlCommand("SELECT 1", conn) { CommandTimeout = 2 };
        await cmd.ExecuteScalarAsync(cts.Token);
    }, cts.Token);

    _ = checkTask.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);

    try
    {
        var completed = await Task.WhenAny(checkTask, Task.Delay(TimeSpan.FromSeconds(2), ct));
        if (completed != checkTask)
        {
            cts.Cancel();
            return Results.Json(new { status = "error", db = false }, statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        await checkTask;
        return Results.Ok(new { status = "ok", db = true });
    }
    catch
    {
        return Results.Json(new { status = "error", db = false }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapControllers();
app.MapFallbackToFile("index.html");

app.Run();
