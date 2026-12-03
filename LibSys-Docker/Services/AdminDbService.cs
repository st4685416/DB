using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using LibSysWeb.Data;
using LibSysWeb.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LibSysWeb.Services;

public class AdminDbService
{
    private readonly NpgsqlDataSource _dataSource;
    private readonly LibraryDbContext _db;

    public AdminDbService(NpgsqlDataSource dataSource, LibraryDbContext db)
    {
        _dataSource = dataSource;
        _db = db;
    }

    public async Task<DbAdminOverviewDto> GetOverviewAsync()
    {
        await using var conn = await _dataSource.OpenConnectionAsync();

        string version = "";
        string dbName = "";
        string dbSize = "";
        int connections = 0;

        await using (var cmd = new NpgsqlCommand(@"
            SELECT
                version(),
                current_database(),
                pg_size_pretty(pg_database_size(current_database())),
                (SELECT count(*)::int FROM pg_stat_activity WHERE datname = current_database())
        ", conn))
        await using (var reader = await cmd.ExecuteReaderAsync())
        {
            if (await reader.ReadAsync())
            {
                version = reader.GetString(0).Split(',')[0];
                dbName = reader.GetString(1);
                dbSize = reader.GetString(2);
                connections = reader.GetInt32(3);
            }
        }

        var tables = new List<DbTableStatDto>();
        await using (var cmd = new NpgsqlCommand(@"
            SELECT
                relname,
                pg_table_size(relid),
                pg_indexes_size(relid)
            FROM pg_stat_user_tables
            WHERE schemaname = 'public';
        ", conn))
        await using (var reader = await cmd.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                tables.Add(new DbTableStatDto(
                    reader.GetString(0),
                    0,
                    reader.GetInt64(1),
                    reader.GetInt64(2)
                ));
            }
        }

        if (tables.Count > 0)
        {
            using var identifier = new NpgsqlCommandBuilder();
            await using var counts = new NpgsqlBatch(conn);
            foreach (var table in tables)
            {
                var tableName = identifier.QuoteIdentifier(table.TableName);
                counts.BatchCommands.Add(new NpgsqlBatchCommand($"SELECT count(*) FROM ONLY public.{tableName}"));
            }

            await using var reader = await counts.ExecuteReaderAsync();
            for (int i = 0; i < tables.Count; i++)
            {
                await reader.ReadAsync();
                tables[i] = tables[i] with { RowCount = reader.GetInt64(0) };
                await reader.NextResultAsync();
            }
        }

        var indexes = new List<DbIndexDto>();
        await using (var cmd = new NpgsqlCommand(@"
            SELECT tablename, indexname, indexdef
            FROM pg_indexes
            WHERE schemaname = 'public'
            ORDER BY tablename, indexname;
        ", conn))
        await using (var reader = await cmd.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                indexes.Add(new DbIndexDto(reader.GetString(0), reader.GetString(1), reader.GetString(2)));
            }
        }

        var triggers = new List<DbTriggerDto>();
        await using (var cmd = new NpgsqlCommand(@"
            SELECT trigger_name, event_object_table, event_manipulation, action_timing
            FROM information_schema.triggers
            WHERE trigger_schema = 'public'
            ORDER BY event_object_table, trigger_name;
        ", conn))
        await using (var reader = await cmd.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                triggers.Add(new DbTriggerDto(
                    reader.GetString(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.GetString(3)
                ));
            }
        }

        var logs = await _db.AuditLogs
            .OrderByDescending(a => a.CreatedAt)
            .Take(50)
            .Select(a => new AuditLogDto(
                a.Id,
                a.TableName,
                a.RecordId,
                a.Action.ToString(),
                a.ActorUsername,
                a.Details,
                a.CreatedAt.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss")
            ))
            .ToListAsync();

        return new DbAdminOverviewDto
        {
            PostgresVersion = version,
            DatabaseName = dbName,
            DatabaseSizePretty = dbSize,
            ActiveConnections = connections,
            Tables = tables.OrderByDescending(t => t.TotalSizeBytes)
                .ThenBy(t => t.TableName, StringComparer.Ordinal).ToList(),
            Indexes = indexes,
            Triggers = triggers,
            RecentAuditLogs = logs
        };
    }

    public async Task<(bool Ok, string Error, SqlQueryResultDto? Data)> ExecuteReadOnlySqlAsync(string sql)
    {
        if (string.IsNullOrWhiteSpace(sql))
            return (false, "SQL-запит не може бути порожнім.", null);

        string trimmed = sql.Trim().TrimEnd(';').Trim();
        if (trimmed.Contains(';') || trimmed.Contains("--") || trimmed.Contains("/*") || trimmed.Contains("*/"))
            return (false, "Дозволено виконання лише одного чистого SQL-запиту без коментарів та крапок з комою.", null);

        if (!Regex.IsMatch(trimmed, @"^(SELECT|WITH|EXPLAIN)\b", RegexOptions.IgnoreCase))
            return (false, "Консоль працює у режимі читання: дозволені лише запити SELECT, WITH або EXPLAIN.", null);

        // Прибираємо рядкові літерали '...' перед перевіркою заборонених SQL-токенів, щоб не блокувати безпечні умови на кшталт ILIKE '%update%'
        string sqlOutsideStrings = Regex.Replace(trimmed, @"'([^']|'')*'", "''");
        if (Regex.IsMatch(sqlOutsideStrings, @"\b(INSERT|UPDATE|DELETE|DROP|ALTER|TRUNCATE|CREATE|GRANT|REVOKE|COPY|CALL|DO|SET|RESET|EXECUTE|PREPARE|DEALLOCATE|LOCK|INTO|VACUUM|STAFF_USERS|PG_READ_FILE|PG_READ_BINARY_FILE|PG_LS_DIR|PG_STAT_FILE|PG_TERMINATE_BACKEND|PG_CANCEL_BACKEND|PG_RELOAD_CONF|LO_IMPORT|LO_EXPORT|DBLINK)\b", RegexOptions.IgnoreCase) ||
            Regex.IsMatch(sqlOutsideStrings, @"\bFOR\s+(UPDATE|NO\s+KEY\s+UPDATE|SHARE|KEY\s+SHARE)\b", RegexOptions.IgnoreCase))
            return (false, "Запит містить заборонені для режиму читання ключові слова або службові функції.", null);

        await using var conn = await _dataSource.OpenConnectionAsync();
        await using var tx = await conn.BeginTransactionAsync();

        try
        {
            await using (var guardCmd = new NpgsqlCommand(
                "SET LOCAL TRANSACTION READ ONLY; SET LOCAL ROLE libsys_readonly; SET LOCAL statement_timeout = '3000ms';",
                conn, tx))
            {
                await guardCmd.ExecuteNonQueryAsync();
            }

            var sw = Stopwatch.StartNew();
            var result = new SqlQueryResultDto();

            await using (var cmd = new NpgsqlCommand(trimmed, conn, tx))
            await using (var reader = await cmd.ExecuteReaderAsync())
            {
                for (int i = 0; i < reader.FieldCount; i++)
                    result.Columns.Add(reader.GetName(i));

                int count = 0;
                while (await reader.ReadAsync() && count < 200)
                {
                    var row = new Dictionary<string, object?>();
                    for (int i = 0; i < reader.FieldCount; i++)
                    {
                        var val = reader.IsDBNull(i) ? null : reader.GetValue(i);
                        row[result.Columns[i]] = val is byte[] bytes ? $"[BYTEA {bytes.Length} B]" : val?.ToString();
                    }
                    result.Rows.Add(row);
                    count++;
                }
                result.RowCount = count;
            }

            sw.Stop();
            result.ExecutionTimeMs = Math.Round(sw.Elapsed.TotalMilliseconds, 2);

            await tx.RollbackAsync();
            return (true, string.Empty, result);
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            return (false, $"Помилка PostgreSQL: {ex.Message}", null);
        }
    }

    public async Task<string> GenerateSqlBackupAsync()
    {
        var sb = new StringBuilder();
        sb.AppendLine("-- ============================================================================");
        sb.AppendLine($"-- LibSys PostgreSQL Logical Backup ({DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC)");
        sb.AppendLine("-- ============================================================================");
        sb.AppendLine("BEGIN;");
        sb.AppendLine();

        static string Esc(string? s) => s == null ? "NULL" : $"'{s.Replace("'", "''")}'";
        static string Dec(decimal d) => d.ToString(CultureInfo.InvariantCulture);
        static string Ts(DateTime? dt) => dt.HasValue ? $"'{dt.Value.ToUniversalTime():yyyy-MM-dd HH:mm:ss.ffffff+00}'" : "NULL";
        static string BytesSql(byte[]? data) => (data == null || data.Length == 0)
            ? "NULL"
            : $"decode('{Convert.ToHexString(data)}', 'hex')";

        var settings = await _db.SystemSettings.FirstOrDefaultAsync();
        if (settings != null)
        {
            sb.AppendLine("-- System Settings");
            sb.AppendLine($"INSERT INTO system_settings (id, max_books_per_reader, short_loan_days, long_loan_days, ban_days_for_short_loan, penalty_base_amount, penalty_percent, new_book_age_threshold, rare_book_copies_threshold) VALUES ({settings.Id}, {settings.MaxBooksPerReader}, {settings.ShortLoanDays}, {settings.LongLoanDays}, {settings.BanDaysForShortLoan}, {Dec(settings.PenaltyBaseAmount)}, {Dec(settings.PenaltyPercent)}, {settings.NewBookAgeThreshold}, {settings.RareBookCopiesThreshold}) ON CONFLICT (id) DO NOTHING;");
            sb.AppendLine();
        }

        sb.AppendLine("-- Staff Users");
        foreach (var u in await _db.StaffUsers.OrderBy(x => x.Id).ToListAsync())
            sb.AppendLine($"INSERT INTO staff_users (id, username, password_hash, full_name, role, is_active, created_at, last_login_at) VALUES ({u.Id}, {Esc(u.Username)}, {Esc(u.PasswordHash)}, {Esc(u.FullName)}, '{u.Role.ToCode()}'::staff_role, {(u.IsActive ? "TRUE" : "FALSE")}, {Ts(u.CreatedAt)}, {Ts(u.LastLoginAt)}) ON CONFLICT (id) DO NOTHING;");
        sb.AppendLine();

        sb.AppendLine("-- Publishers");
        foreach (var p in await _db.Publishers.OrderBy(x => x.Id).ToListAsync())
            sb.AppendLine($"INSERT INTO publishers (id, name, is_archived, created_at) VALUES ({p.Id}, {Esc(p.Name)}, {(p.IsArchived ? "TRUE" : "FALSE")}, {Ts(p.CreatedAt)}) ON CONFLICT (id) DO NOTHING;");
        sb.AppendLine();

        sb.AppendLine("-- Authors");
        foreach (var a in await _db.Authors.OrderBy(x => x.Id).ToListAsync())
            sb.AppendLine($"INSERT INTO authors (id, last_name, first_name, middle_name, pseudonym, is_archived, created_at) VALUES ({a.Id}, {Esc(a.LastName)}, {Esc(a.FirstName)}, {Esc(a.MiddleName)}, {Esc(a.Pseudonym)}, {(a.IsArchived ? "TRUE" : "FALSE")}, {Ts(a.CreatedAt)}) ON CONFLICT (id) DO NOTHING;");
        sb.AppendLine();

        sb.AppendLine("-- Tags");
        foreach (var t in await _db.Tags.OrderBy(x => x.Id).ToListAsync())
            sb.AppendLine($"INSERT INTO tags (id, name, is_archived) VALUES ({t.Id}, {Esc(t.Name)}, {(t.IsArchived ? "TRUE" : "FALSE")}) ON CONFLICT (id) DO NOTHING;");
        sb.AppendLine();

        sb.AppendLine("-- Books (including BYTEA covers)");
        foreach (var b in await _db.Books.OrderBy(x => x.Id).ToListAsync())
            sb.AppendLine($"INSERT INTO books (id, title, publication_year, price, publisher_id, cover_image, cover_mime, is_archived, created_at, updated_at) VALUES ({b.Id}, {Esc(b.Title)}, {b.PublicationYear}, {Dec(b.Price)}, {b.PublisherId}, {BytesSql(b.CoverImage)}, {Esc(b.CoverMime)}, {(b.IsArchived ? "TRUE" : "FALSE")}, {Ts(b.CreatedAt)}, {Ts(b.UpdatedAt)}) ON CONFLICT (id) DO NOTHING;");
        sb.AppendLine();

        sb.AppendLine("-- Book Authors & Book Tags");
        foreach (var b in await _db.Books.Include(x => x.Authors).Include(x => x.Tags).OrderBy(x => x.Id).ToListAsync())
        {
            foreach (var a in b.Authors.OrderBy(x => x.Id))
                sb.AppendLine($"INSERT INTO book_authors (book_id, author_id) VALUES ({b.Id}, {a.Id}) ON CONFLICT DO NOTHING;");
            foreach (var t in b.Tags.OrderBy(x => x.Id))
                sb.AppendLine($"INSERT INTO book_tags (book_id, tag_id) VALUES ({b.Id}, {t.Id}) ON CONFLICT DO NOTHING;");
        }
        sb.AppendLine();

        sb.AppendLine("-- Book Copies");
        foreach (var bc in await _db.BookCopies.OrderBy(x => x.Id).ToListAsync())
            sb.AppendLine($"INSERT INTO book_copies (id, book_id, arrival_date, state_score, status, updated_at) VALUES ({bc.Id}, {bc.BookId}, '{bc.ArrivalDate:yyyy-MM-dd}', {bc.StateScore}, '{bc.Status.ToCode()}'::book_copy_status, {Ts(bc.UpdatedAt)}) ON CONFLICT (id) DO NOTHING;");
        sb.AppendLine();

        sb.AppendLine("-- Readers");
        foreach (var r in await _db.Readers.OrderBy(x => x.Id).ToListAsync())
            sb.AppendLine($"INSERT INTO readers (id, last_name, first_name, middle_name, passport_number, phone, email, birth_date, created_at, updated_at) VALUES ({r.Id}, {Esc(r.LastName)}, {Esc(r.FirstName)}, {Esc(r.MiddleName)}, {Esc(r.PassportNumber)}, {Esc(r.Phone)}, {Esc(r.Email)}, '{r.BirthDate:yyyy-MM-dd}', {Ts(r.CreatedAt)}, {Ts(r.UpdatedAt)}) ON CONFLICT (id) DO NOTHING;");
        sb.AppendLine();

        sb.AppendLine("-- Loans");
        sb.AppendLine("ALTER TABLE loans DISABLE TRIGGER trg_audit_loans;");
        foreach (var l in await _db.Loans.OrderBy(x => x.Id).ToListAsync())
        {
            string staffId = l.StaffUserId.HasValue ? l.StaffUserId.Value.ToString(CultureInfo.InvariantCulture) : "NULL";
            sb.AppendLine($"INSERT INTO loans (id, reader_id, book_copy_id, staff_user_id, issue_date, expected_return_date, actual_return_date, is_lost, payment_date, is_loss_paid, fixed_price, fixed_penalty_base, fixed_penalty_percent) VALUES ({l.Id}, {l.ReaderId}, {l.BookCopyId}, {staffId}, {Ts(l.IssueDate)}, '{l.ExpectedReturnDate:yyyy-MM-dd}', {Ts(l.ActualReturnDate)}, {(l.IsLost ? "TRUE" : "FALSE")}, {Ts(l.PaymentDate)}, {(l.IsLossPaid ? "TRUE" : "FALSE")}, {Dec(l.FixedPrice)}, {Dec(l.FixedPenaltyBaseAmount)}, {Dec(l.FixedPenaltyPercent)}) ON CONFLICT (id) DO NOTHING;");
        }
        sb.AppendLine("ALTER TABLE loans ENABLE TRIGGER trg_audit_loans;");
        sb.AppendLine();

        sb.AppendLine("-- Audit Logs");
        foreach (var a in await _db.AuditLogs.OrderBy(x => x.Id).ToListAsync())
        {
            string recId = a.RecordId.HasValue ? a.RecordId.Value.ToString(CultureInfo.InvariantCulture) : "NULL";
            sb.AppendLine($"INSERT INTO audit_logs (id, table_name, record_id, action, actor_username, details, created_at) VALUES ({a.Id}, {Esc(a.TableName)}, {recId}, '{a.Action.ToCode()}'::audit_action_type, {Esc(a.ActorUsername)}, {Esc(a.Details)}, {Ts(a.CreatedAt)}) ON CONFLICT (id) DO NOTHING;");
        }
        sb.AppendLine();

        sb.AppendLine("-- Synchronize SERIAL/BIGSERIAL sequences");
        foreach (var tbl in new[] { "staff_users", "publishers", "authors", "tags", "books", "book_copies", "readers", "loans", "audit_logs" })
            sb.AppendLine($"SELECT setval('{tbl}_id_seq', COALESCE((SELECT MAX(id) FROM {tbl}), 1), EXISTS(SELECT 1 FROM {tbl}));");

        sb.AppendLine();
        sb.AppendLine("COMMIT;");
        return sb.ToString();
    }
}
