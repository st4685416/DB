using LibSysWeb.Data;
using LibSysWeb.Models;
using Microsoft.EntityFrameworkCore;

namespace LibSysWeb.Services;

public class DataQueryService
{
    private readonly LibraryDbContext _db;

    public DataQueryService(LibraryDbContext db)
    {
        _db = db;
    }

    public async Task<DashboardSummaryDto> GetDashboardSummaryAsync()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        int totalBooks = await _db.Books.CountAsync(b => !b.IsArchived);
        var copyCounts = await _db.BookCopies
            .GroupBy(c => c.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync();

        int available = copyCounts.FirstOrDefault(x => x.Status == BookCopyStatus.Available)?.Count ?? 0;
        int loaned = copyCounts.FirstOrDefault(x => x.Status == BookCopyStatus.Loaned)?.Count ?? 0;
        int lost = copyCounts.FirstOrDefault(x => x.Status == BookCopyStatus.Lost)?.Count ?? 0;
        int writtenOff = copyCounts.FirstOrDefault(x => x.Status == BookCopyStatus.WrittenOff)?.Count ?? 0;

        int totalReaders = await _db.Readers.CountAsync();
        int readersWithBooks = await _db.Loans
            .Where(l => l.ActualReturnDate == null && !l.IsLost)
            .Select(l => l.ReaderId)
            .Distinct()
            .CountAsync();

        var activeAndUnpaidLoans = await _db.Loans
            .Where(l => !l.IsLossPaid || (l.ActualReturnDate == null && !l.IsLost && l.ExpectedReturnDate < today))
            .ToListAsync();

        var debtors = activeAndUnpaidLoans
            .Where(l => l.CalculateCurrentDebt() > 0)
            .GroupBy(l => l.ReaderId)
            .ToList();

        int overdueCount = await _db.Loans
            .CountAsync(l => l.ActualReturnDate == null && !l.IsLost && l.ExpectedReturnDate < today);

        var recent = await GetJournalAsync(DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-60)), today);

        var topBooksRaw = await _db.Loans
            .Include(l => l.BookCopy).ThenInclude(bc => bc.Book).ThenInclude(b => b.Authors)
            .GroupBy(l => l.BookCopy.BookId)
            .Select(g => new { BookId = g.Key, Count = g.LongCount() })
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.BookId)
            .Take(10)
            .ToListAsync();

        var topBookIds = topBooksRaw.Select(x => x.BookId).ToList();
        var topBookEntities = await _db.Books
            .Include(b => b.Authors)
            .Where(b => topBookIds.Contains(b.Id))
            .ToDictionaryAsync(b => b.Id);

        var topBooks = topBooksRaw
            .Where(x => topBookEntities.ContainsKey(x.BookId))
            .Select(x =>
            {
                var book = topBookEntities[x.BookId];
                return new TopBookDto
                {
                    BookId = book.Id,
                    Title = book.Title,
                    Authors = string.Join(", ", book.Authors.Select(a => a.DisplayName)),
                    LoansCount = x.Count
                };
            }).ToList();

        return new DashboardSummaryDto
        {
            TotalBooks = totalBooks,
            TotalCopies = available + loaned + lost + writtenOff,
            AvailableCopies = available,
            LoanedCopies = loaned,
            LostCopies = lost,
            WrittenOffCopies = writtenOff,
            TotalReaders = totalReaders,
            ReadersWithBooks = readersWithBooks,
            DebtorsCount = debtors.Count,
            TotalDebtAmount = Math.Round(activeAndUnpaidLoans.Sum(l => l.CalculateCurrentDebt()), 2),
            OverdueLoansCount = overdueCount,
            RecentOperations = recent.Take(10).ToList(),
            TopBooks = topBooks
        };
    }

    public async Task<List<CatalogItemDto>> GetCatalogAsync(
        string? searchQuery,
        CatalogSortOption sortOption,
        HashSet<int> authorIds,
        HashSet<int> publisherIds,
        HashSet<int> years,
        HashSet<int> tagIds,
        bool showArchived = false)
    {
        var query = _db.Books
            .Include(b => b.Publisher)
            .Include(b => b.Authors)
            .Include(b => b.Tags)
            .Include(b => b.BookCopies)
            .Where(b => b.IsArchived == showArchived)
            .AsQueryable();

        if (authorIds.Count > 0) query = query.Where(b => b.Authors.Any(a => authorIds.Contains(a.Id)));
        if (publisherIds.Count > 0) query = query.Where(b => publisherIds.Contains(b.PublisherId));
        if (years.Count > 0) query = query.Where(b => years.Contains(b.PublicationYear));
        if (tagIds.Count > 0) query = query.Where(b => b.Tags.Any(t => tagIds.Contains(t.Id)));

        query = sortOption switch
        {
            CatalogSortOption.TitleDesc => query.OrderByDescending(b => b.Title),
            CatalogSortOption.PublisherAsc => query.OrderBy(b => b.Publisher.Name).ThenBy(b => b.Title),
            CatalogSortOption.PublisherDesc => query.OrderByDescending(b => b.Publisher.Name).ThenBy(b => b.Title),
            CatalogSortOption.YearNewest => query.OrderByDescending(b => b.PublicationYear).ThenBy(b => b.Title),
            CatalogSortOption.YearOldest => query.OrderBy(b => b.PublicationYear).ThenBy(b => b.Title),
            _ => query.OrderBy(b => b.Title)
        };

        var rawBooks = await query.ToListAsync();

        if (!string.IsNullOrWhiteSpace(searchQuery))
        {
            rawBooks = rawBooks.Where(b =>
                $"{b.Title} {b.Publisher.Name} {string.Join(" ", b.Authors.Select(a => a.DisplayName))}"
                    .ContainsAllSearchTerms(searchQuery)).ToList();
        }

        return rawBooks.Select(b => new CatalogItemDto
        {
            Id = b.Id,
            Title = b.Title,
            Publisher = b.Publisher.Name,
            PublisherId = b.PublisherId,
            PublicationYear = b.PublicationYear,
            Price = b.Price,
            Authors = string.Join(", ", b.Authors.Select(a => a.DisplayName)),
            Tags = string.Join(", ", b.Tags.Select(t => t.Name)),
            TotalCopies = b.BookCopies.Count(bc => bc.Status == BookCopyStatus.Available || bc.Status == BookCopyStatus.Loaned),
            AvailableCopies = b.BookCopies.Count(bc => bc.Status == BookCopyStatus.Available),
            HasCover = b.CoverImage != null && b.CoverImage.Length > 0
        }).ToList();
    }

    public async Task<BookDetailsDto?> GetBookDetailsAsync(int bookId)
    {
        var b = await _db.Books
            .Include(x => x.Authors)
            .Include(x => x.Tags)
            .FirstOrDefaultAsync(x => x.Id == bookId);

        if (b == null) return null;

        return new BookDetailsDto
        {
            Id = b.Id,
            Title = b.Title,
            PublicationYear = b.PublicationYear,
            Price = b.Price,
            PublisherId = b.PublisherId,
            AuthorIds = b.Authors.Select(a => a.Id).ToList(),
            TagIds = b.Tags.Select(t => t.Id).ToList(),
            ArchivedAttachedTags = b.Tags
                .Where(t => t.IsArchived)
                .Select(t => new DictionaryItemDto { Id = t.Id, Name = t.Name, IsArchived = true })
                .ToList(),
            HasCover = b.CoverImage != null && b.CoverImage.Length > 0
        };
    }

    public async Task<(byte[]? Bytes, string Mime)?> GetBookCoverAsync(int bookId)
    {
        var data = await _db.Books
            .Where(b => b.Id == bookId)
            .Select(b => new { b.CoverImage, b.CoverMime })
            .FirstOrDefaultAsync();

        if (data?.CoverImage == null || data.CoverImage.Length == 0) return null;
        return (data.CoverImage, string.IsNullOrWhiteSpace(data.CoverMime) ? "image/png" : data.CoverMime);
    }

    public async Task<object> GetCatalogFiltersAsync()
    {
        var authors = await _db.Authors
            .Where(a => !a.IsArchived)
            .OrderBy(a => a.LastName).ThenBy(a => a.Pseudonym)
            .ToListAsync();

        var publishers = await _db.Publishers
            .Where(p => !p.IsArchived)
            .OrderBy(p => p.Name)
            .Select(p => new DictionaryItemDto { Id = p.Id, Name = p.Name, IsArchived = p.IsArchived })
            .ToListAsync();

        var years = await _db.Books
            .Where(b => !b.IsArchived)
            .Select(b => (int)b.PublicationYear)
            .Distinct()
            .OrderByDescending(y => y)
            .ToListAsync();

        var tags = await _db.Tags
            .Where(t => !t.IsArchived)
            .OrderBy(t => t.Name)
            .Select(t => new DictionaryItemDto { Id = t.Id, Name = t.Name, IsArchived = t.IsArchived })
            .ToListAsync();

        return new
        {
            authors = authors.Select(a => new DictionaryAuthorDto
            {
                Id = a.Id,
                LastName = a.LastName,
                FirstName = a.FirstName,
                MiddleName = a.MiddleName,
                Pseudonym = a.Pseudonym,
                DisplayName = a.DisplayName,
                IsArchived = a.IsArchived
            }),
            publishers,
            years,
            tags
        };
    }

    public async Task<List<InventoryItemDto>> GetInventoryAsync(
        string? searchQuery,
        InventorySortOption sortOption,
        bool showAvailable,
        bool showLoaned,
        bool showLost,
        bool showWrittenOff)
    {
        var statuses = new List<BookCopyStatus>();
        if (showAvailable) statuses.Add(BookCopyStatus.Available);
        if (showLoaned) statuses.Add(BookCopyStatus.Loaned);
        if (showLost) statuses.Add(BookCopyStatus.Lost);
        if (showWrittenOff) statuses.Add(BookCopyStatus.WrittenOff);

        if (statuses.Count == 0) return new List<InventoryItemDto>();

        var list = await _db.BookCopies
            .Include(bc => bc.Book).ThenInclude(b => b.Authors)
            .Include(bc => bc.Book).ThenInclude(b => b.Publisher)
            .Where(bc => statuses.Contains(bc.Status))
            .ToListAsync();

        if (!string.IsNullOrWhiteSpace(searchQuery))
        {
            bool isSingleNumber = int.TryParse(searchQuery.Trim(), out int copyId);
            list = list.Where(bc =>
            {
                if (isSingleNumber && bc.Id == copyId) return true;
                string fullSearchString =
                    $"{bc.Book.Title} {bc.Book.Publisher.Name} {string.Join(" ", bc.Book.Authors.Select(a => a.DisplayName))}";
                return fullSearchString.ContainsAllSearchTerms(searchQuery);
            }).ToList();
        }

        list = sortOption switch
        {
            InventorySortOption.StateBest => list.OrderByDescending(bc => bc.StateScore).ThenBy(bc => bc.Id).ToList(),
            InventorySortOption.DateNewest => list.OrderByDescending(bc => bc.ArrivalDate).ThenByDescending(bc => bc.Id).ToList(),
            InventorySortOption.DateOldest => list.OrderBy(bc => bc.ArrivalDate).ThenBy(bc => bc.Id).ToList(),
            _ => list.OrderBy(bc => bc.StateScore).ThenBy(bc => bc.Id).ToList()
        };

        return list.Select(bc => new InventoryItemDto
        {
            BookId = bc.BookId,
            CopyId = bc.Id,
            Title = bc.Book.Title,
            Authors = string.Join(", ", bc.Book.Authors.Select(a => a.DisplayName)),
            Publisher = bc.Book.Publisher.Name,
            PublicationYear = bc.Book.PublicationYear,
            StateScore = bc.StateScore,
            StatusCode = bc.Status.ToCode(),
            StatusLabel = bc.Status.ToLocalizedString(),
            ArrivalDate = bc.ArrivalDate.ToString("dd.MM.yyyy"),
            IsBookArchived = bc.Book.IsArchived || bc.Book.Publisher.IsArchived || bc.Book.Authors.Any(a => a.IsArchived)
        }).ToList();
    }

    public async Task<List<ReaderItemDto>> GetReadersAsync(string? searchQuery, bool debtorsOnly)
    {
        var readersList = await _db.Readers
            .Include(r => r.Loans)
            .OrderBy(r => r.LastName).ThenBy(r => r.FirstName)
            .ToListAsync();

        if (debtorsOnly)
        {
            readersList = readersList
                .Where(r => r.Loans.Any(l => !l.IsLossPaid || l.CalculateCurrentDebt() > 0))
                .ToList();
        }

        if (!string.IsNullOrWhiteSpace(searchQuery))
        {
            readersList = readersList.Where(r =>
                $"{r.FullName} {r.PassportNumber} {r.Phone} {r.Email}".ContainsAllSearchTerms(searchQuery)
            ).ToList();
        }

        return readersList.Select(r => new ReaderItemDto
        {
            Id = r.Id,
            LastName = r.LastName ?? "",
            FirstName = r.FirstName ?? "",
            MiddleName = string.IsNullOrWhiteSpace(r.MiddleName) ? "—" : r.MiddleName,
            BirthDate = r.BirthDate.ToString("dd.MM.yyyy"),
            PassportNumber = r.PassportNumber,
            Phone = r.Phone,
            Email = string.IsNullOrWhiteSpace(r.Email) ? "—" : r.Email,
            TotalDebt = Math.Round(r.Loans.Where(l => !l.IsLossPaid).Sum(l => l.CalculateCurrentDebt()), 2),
            ActiveLoansCount = r.Loans.Count(l => l.ActualReturnDate == null && !l.IsLost)
        }).ToList();
    }

    public async Task<ReaderProfileDto?> GetReaderProfileAsync(int readerId)
    {
        var reader = await _db.Readers.FindAsync(readerId);
        if (reader == null) return null;

        var loans = await _db.Loans
            .Include(l => l.BookCopy).ThenInclude(c => c.Book)
            .Where(l => l.ReaderId == readerId)
            .OrderByDescending(l => l.IssueDate)
            .ToListAsync();

        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var loanDtos = loans.Select(l =>
        {
            bool isReturned = l.ActualReturnDate.HasValue && !l.IsLost;
            bool isOverdue = !l.IsLost && !l.ActualReturnDate.HasValue && l.ExpectedReturnDate < today;
            string statusCode = l.IsLost ? "lost" : isReturned ? "returned" : isOverdue ? "overdue" : "loaned";
            string statusLabel = l.IsLost ? "Втрачено" : isReturned ? "Повернено" : isOverdue ? "Прострочено" : "На руках";

            return new ReaderLoanDto
            {
                LoanId = l.Id,
                BookTitle = l.BookCopy.Book.Title,
                CopyId = l.BookCopyId,
                CopyStateScore = l.BookCopy.StateScore,
                IssueDate = l.IssueDate.ToLocalTime().ToString("dd.MM.yyyy"),
                ExpectedReturnDate = l.ExpectedReturnDate.ToString("dd.MM.yyyy"),
                ActualReturnDate = l.ActualReturnDate?.ToLocalTime().ToString("dd.MM.yyyy"),
                IsLost = l.IsLost,
                IsReturned = isReturned,
                IsOverdue = isOverdue,
                IsLossPaid = l.IsLossPaid,
                CurrentDebt = l.CalculateCurrentDebt(),
                StatusCode = statusCode,
                StatusLabel = statusLabel
            };
        }).ToList();

        var unpaidDebts = loans
            .Where(l => !l.IsLossPaid || l.ActualReturnDate == null)
            .Select(l =>
            {
                decimal debt = l.CalculateCurrentDebt();
                bool isPayable = l.IsLost || l.ActualReturnDate.HasValue;
                string statusLabel = l.IsLost
                    ? "Втрачено (пеня зростає до оплати)"
                    : l.ActualReturnDate.HasValue
                        ? "Повернено (фіксований борг)"
                        : "На руках (пеня зростає)";
                return new UnpaidDebtDto
                {
                    LoanId = l.Id,
                    BookTitle = l.BookCopy.Book.Title,
                    CopyId = l.BookCopyId,
                    StatusLabel = statusLabel,
                    DebtAmount = debt,
                    IsPayable = isPayable
                };
            })
            .Where(x => x.DebtAmount > 0)
            .ToList();

        return new ReaderProfileDto
        {
            Id = reader.Id,
            FullName = reader.FullName,
            LastName = reader.LastName ?? "",
            FirstName = reader.FirstName ?? "",
            MiddleName = reader.MiddleName,
            PassportNumber = reader.PassportNumber,
            Phone = reader.Phone,
            Email = reader.Email,
            BirthDate = reader.BirthDate.ToString("dd.MM.yyyy"),
            BirthDateIso = reader.BirthDate.ToString("yyyy-MM-dd"),
            TotalDebt = Math.Round(loans.Where(l => !l.IsLossPaid).Sum(l => l.CalculateCurrentDebt()), 2),
            ActiveLoansCount = loans.Count(l => l.ActualReturnDate == null && !l.IsLost),
            Loans = loanDtos,
            UnpaidDebts = unpaidDebts
        };
    }

    public async Task<List<AvailableCopyDto>> GetAvailableCopiesForIssueAsync(string? searchQuery)
    {
        var list = await _db.BookCopies
            .Include(bc => bc.Book).ThenInclude(b => b.Authors)
            .Include(bc => bc.Book).ThenInclude(b => b.Publisher)
            .Where(bc => bc.Status == BookCopyStatus.Available
                         && !bc.Book.IsArchived
                         && !bc.Book.Publisher.IsArchived
                         && !bc.Book.Authors.Any(a => a.IsArchived))
            .OrderByDescending(bc => bc.ArrivalDate)
            .ToListAsync();

        if (!string.IsNullOrWhiteSpace(searchQuery))
        {
            bool isSingleNumber = int.TryParse(searchQuery.Trim(), out int copyId);
            list = list.Where(bc =>
            {
                if (isSingleNumber && bc.Id == copyId) return true;
                string fullSearchString =
                    $"{bc.Book.Title} {bc.Book.Publisher.Name} {string.Join(" ", bc.Book.Authors.Select(a => a.DisplayName))}";
                return fullSearchString.ContainsAllSearchTerms(searchQuery);
            }).ToList();
        }

        return list.Select(bc => new AvailableCopyDto
        {
            CopyId = bc.Id,
            Title = bc.Book.Title,
            Authors = string.Join(", ", bc.Book.Authors.Select(a => a.DisplayName)),
            Publisher = bc.Book.Publisher.Name,
            PublicationYear = bc.Book.PublicationYear,
            StateScore = bc.StateScore
        }).ToList();
    }

    public async Task<List<JournalItemDto>> GetJournalAsync(DateOnly startDate, DateOnly endDate)
    {
        var startUtc = startDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var endUtc = endDate.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc);

        var loans = await _db.Loans
            .Include(l => l.Reader)
            .Include(l => l.BookCopy).ThenInclude(bc => bc.Book).ThenInclude(b => b.Authors)
            .Where(l =>
                (l.IssueDate >= startUtc && l.IssueDate <= endUtc) ||
                (l.ActualReturnDate != null && l.ActualReturnDate >= startUtc && l.ActualReturnDate <= endUtc))
            .ToListAsync();

        var journal = new List<JournalItemDto>();

        foreach (var l in loans)
        {
            string bookTitle = l.BookCopy.Book.Title;
            string authors = string.Join(", ", l.BookCopy.Book.Authors.Select(a => a.DisplayName));
            string readerName = l.Reader.FullName;

            if (l.IssueDate >= startUtc && l.IssueDate <= endUtc)
            {
                journal.Add(new JournalItemDto
                {
                    LoanId = l.Id,
                    Date = l.IssueDate.ToLocalTime().ToString("dd.MM.yyyy HH:mm"),
                    DateValue = l.IssueDate,
                    BookTitle = bookTitle,
                    Authors = authors,
                    CopyId = l.BookCopyId,
                    ReaderName = readerName,
                    ReaderId = l.ReaderId,
                    OperationCode = "issue",
                    OperationLabel = "Видано"
                });
            }

            if (l.ActualReturnDate.HasValue && l.ActualReturnDate.Value >= startUtc && l.ActualReturnDate.Value <= endUtc)
            {
                journal.Add(new JournalItemDto
                {
                    LoanId = l.Id,
                    Date = l.ActualReturnDate.Value.ToLocalTime().ToString("dd.MM.yyyy HH:mm"),
                    DateValue = l.ActualReturnDate.Value,
                    BookTitle = bookTitle,
                    Authors = authors,
                    CopyId = l.BookCopyId,
                    ReaderName = readerName,
                    ReaderId = l.ReaderId,
                    OperationCode = l.IsLost ? "loss" : "return",
                    OperationLabel = l.IsLost ? "Втрачено" : "Повернено"
                });
            }
        }

        return journal.OrderByDescending(j => j.DateValue).ToList();
    }

    public async Task<SystemSettingsDto?> GetSystemSettingsAsync()
    {
        var s = await _db.SystemSettings.FirstOrDefaultAsync();
        if (s == null) return null;

        return new SystemSettingsDto
        {
            MaxBooksPerReader = s.MaxBooksPerReader,
            ShortLoanDays = s.ShortLoanDays,
            LongLoanDays = s.LongLoanDays,
            BanDaysForShortLoan = s.BanDaysForShortLoan,
            PenaltyBaseAmount = s.PenaltyBaseAmount,
            PenaltyPercentDisplay = Math.Round(s.PenaltyPercent * 100m, 2),
            NewBookAgeThreshold = s.NewBookAgeThreshold,
            RareBookCopiesThreshold = s.RareBookCopiesThreshold
        };
    }

    public async Task<OperationResult> SaveSystemSettingsAsync(SystemSettingsDto dto, string actorUsername)
    {
        if (dto.MaxBooksPerReader < 1 || dto.MaxBooksPerReader > 50)
            return OperationResult.Failure("Ліміт книг «на руках» має бути в межах від 1 до 50.");
        if (dto.ShortLoanDays < 1 || dto.ShortLoanDays > 120)
            return OperationResult.Failure("Дедлайн для рідкісних книг має бути в межах від 1 до 120 днів.");
        if (dto.LongLoanDays < dto.ShortLoanDays || dto.LongLoanDays > 365)
            return OperationResult.Failure("Стандартний дедлайн має бути не меншим за дедлайн рідкісних книг і не більшим за 365 днів.");
        if (dto.BanDaysForShortLoan < 0 || dto.BanDaysForShortLoan > 90)
            return OperationResult.Failure("Тривалість бану має бути в межах від 0 до 90 днів.");
        if (dto.PenaltyBaseAmount < 0 || dto.PenaltyBaseAmount > 10000)
            return OperationResult.Failure("Базовий штраф має бути в межах від 0 до 10 000 грн.");
        if (dto.PenaltyPercentDisplay < 0 || dto.PenaltyPercentDisplay > 100)
            return OperationResult.Failure("Пеня від ціни книги має бути в межах від 0 до 100%.");
        if (dto.NewBookAgeThreshold < 0 || dto.NewBookAgeThreshold > 20)
            return OperationResult.Failure("Вік «нової» книги має бути в межах від 0 до 20 років.");
        if (dto.RareBookCopiesThreshold < 0 || dto.RareBookCopiesThreshold > 100)
            return OperationResult.Failure("Поріг «рідкісної» книги має бути в межах від 0 до 100 шт.");

        var s = await _db.SystemSettings.FirstOrDefaultAsync();
        if (s == null) return OperationResult.Failure("Запис налаштувань не знайдено.");

        s.MaxBooksPerReader = dto.MaxBooksPerReader;
        s.ShortLoanDays = dto.ShortLoanDays;
        s.LongLoanDays = dto.LongLoanDays;
        s.BanDaysForShortLoan = dto.BanDaysForShortLoan;
        s.PenaltyBaseAmount = dto.PenaltyBaseAmount;
        s.PenaltyPercent = Math.Round(dto.PenaltyPercentDisplay / 100m, 4);
        s.NewBookAgeThreshold = dto.NewBookAgeThreshold;
        s.RareBookCopiesThreshold = dto.RareBookCopiesThreshold;

        _db.AuditLogs.Add(new AuditLog
        {
            TableName = "system_settings",
            RecordId = 1,
            Action = AuditActionType.Update,
            ActorUsername = actorUsername,
            Details = $"Оновлено системні параметри: ліміт={s.MaxBooksPerReader}, короткий строк={s.ShortLoanDays} дн., стандарт={s.LongLoanDays} дн."
        });

        await _db.SaveChangesAsync();
        return OperationResult.Success("Системні налаштування успішно оновлено.");
    }

    public async Task<List<DictionaryAuthorDto>> GetAuthorsDictionaryAsync(bool showArchived, string? search)
    {
        var authors = await _db.Authors
            .Where(a => a.IsArchived == showArchived)
            .OrderBy(a => a.LastName).ThenBy(a => a.Pseudonym)
            .ToListAsync();

        if (!string.IsNullOrWhiteSpace(search))
        {
            authors = authors.Where(a =>
                $"{a.LastName} {a.FirstName} {a.MiddleName} {a.Pseudonym}".ContainsAllSearchTerms(search)).ToList();
        }

        return authors.Select(a => new DictionaryAuthorDto
        {
            Id = a.Id,
            LastName = a.LastName,
            FirstName = a.FirstName,
            MiddleName = a.MiddleName,
            Pseudonym = a.Pseudonym,
            DisplayName = a.DisplayName,
            IsArchived = a.IsArchived
        }).ToList();
    }

    public async Task<List<DictionaryItemDto>> GetNamedDictionaryAsync(string type, bool showArchived, string? search)
    {
        List<DictionaryItemDto> items = type.ToLowerInvariant() switch
        {
            "publishers" => await _db.Publishers
                .Where(p => p.IsArchived == showArchived)
                .OrderBy(p => p.Name)
                .Select(p => new DictionaryItemDto { Id = p.Id, Name = p.Name, IsArchived = p.IsArchived })
                .ToListAsync(),
            "tags" => await _db.Tags
                .Where(t => t.IsArchived == showArchived)
                .OrderBy(t => t.Name)
                .Select(t => new DictionaryItemDto { Id = t.Id, Name = t.Name, IsArchived = t.IsArchived })
                .ToListAsync(),
            "books" => await _db.Books
                .Where(b => b.IsArchived == showArchived)
                .OrderBy(b => b.Title)
                .Select(b => new DictionaryItemDto { Id = b.Id, Name = b.Title, IsArchived = b.IsArchived })
                .ToListAsync(),
            _ => new List<DictionaryItemDto>()
        };

        if (!string.IsNullOrWhiteSpace(search))
        {
            items = items.Where(x => x.Name.ContainsAllSearchTerms(search)).ToList();
        }

        return items;
    }
}
