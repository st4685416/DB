using LibSysWeb.Data;
using LibSysWeb.Models;
using Microsoft.EntityFrameworkCore;

namespace LibSysWeb.Services;

public class BookEditService
{
    private const int MaxCoverBytes = 5 * 1024 * 1024;
    private static readonly HashSet<string> AllowedCoverMimes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/png", "image/jpeg", "image/jpg", "image/webp", "image/gif"
    };

    private readonly LibraryDbContext _db;

    public BookEditService(LibraryDbContext db)
    {
        _db = db;
    }

    /// <summary>Визначає фактичний растровий MIME-тип за магічними байтами заголовка файлу.</summary>
    private static string? DetectRasterImageMime(byte[] bytes)
    {
        if (bytes.Length >= 8
            && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47
            && bytes[4] == 0x0D && bytes[5] == 0x0A && bytes[6] == 0x1A && bytes[7] == 0x0A)
            return "image/png";

        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
            return "image/jpeg";

        if (bytes.Length >= 6
            && bytes[0] == (byte)'G' && bytes[1] == (byte)'I' && bytes[2] == (byte)'F'
            && bytes[3] == (byte)'8' && (bytes[4] == (byte)'7' || bytes[4] == (byte)'9') && bytes[5] == (byte)'a')
            return "image/gif";

        if (bytes.Length >= 12
            && bytes[0] == (byte)'R' && bytes[1] == (byte)'I' && bytes[2] == (byte)'F' && bytes[3] == (byte)'F'
            && bytes[8] == (byte)'W' && bytes[9] == (byte)'E' && bytes[10] == (byte)'B' && bytes[11] == (byte)'P')
            return "image/webp";

        return null;
    }

    private static (bool Ok, string Error, byte[]? Bytes, string? Mime) ParseAndValidateCover(string? coverBase64, string? coverMimeInput)
    {
        if (string.IsNullOrWhiteSpace(coverBase64))
            return (true, string.Empty, null, null);

        byte[] coverBytes;
        try
        {
            string rawBase64 = coverBase64.Contains(',') ? coverBase64.Split(',', 2)[1] : coverBase64;
            coverBytes = Convert.FromBase64String(rawBase64);
        }
        catch
        {
            return (false, "Некоректний формат зображення обкладинки.", null, null);
        }

        if (coverBytes.Length == 0)
            return (false, "Файл обкладинки порожній.", null, null);
        if (coverBytes.Length > MaxCoverBytes)
            return (false, "Розмір зображення обкладинки не може перевищувати 5 МБ.", null, null);

        if (!string.IsNullOrWhiteSpace(coverMimeInput) && !AllowedCoverMimes.Contains(coverMimeInput.Trim()))
            return (false, "Дозволені формати обкладинки: PNG, JPEG, WEBP або GIF.", null, null);

        string? detectedMime = DetectRasterImageMime(coverBytes);
        if (detectedMime == null)
            return (false, "Файл обкладинки не є дійсним зображенням формату PNG, JPEG, WEBP або GIF.", null, null);

        return (true, string.Empty, coverBytes, detectedMime);
    }

    private static (bool Ok, string Error, string? LastName, string? FirstName, string? MiddleName, string? Pseudonym) NormalizeAndValidateAuthor(CreateAuthorRequest req)
    {
        string? lastName = string.IsNullOrWhiteSpace(req.LastName) ? null : req.LastName.Trim();
        string? firstName = string.IsNullOrWhiteSpace(req.FirstName) ? null : req.FirstName.Trim();
        string? middleName = string.IsNullOrWhiteSpace(req.MiddleName) ? null : req.MiddleName.Trim();
        string? pseudonym = string.IsNullOrWhiteSpace(req.Pseudonym) ? null : req.Pseudonym.Trim();

        bool hasAnyRealPart = lastName != null || firstName != null || middleName != null;
        bool hasFullRealName = lastName != null && firstName != null;
        bool hasPseudo = pseudonym != null;

        if (hasAnyRealPart && !hasFullRealName)
            return (false, "Якщо вказуєте реальне ім'я, обов'язково заповніть Прізвище та Ім'я.", null, null, null, null);
        if (!hasFullRealName && !hasPseudo)
            return (false, "Заповніть (Прізвище та Ім'я) і/або (Псевдонім).", null, null, null, null);

        if ((lastName != null && lastName.Length > 80) || (firstName != null && firstName.Length > 80) || (middleName != null && middleName.Length > 80))
            return (false, "Прізвище, ім'я та по батькові не можуть перевищувати 80 символів.", null, null, null, null);
        if (pseudonym != null && pseudonym.Length > 100)
            return (false, "Псевдонім не може перевищувати 100 символів.", null, null, null, null);

        if ((lastName != null && !CoreExtensions.IsValidAuthorName(lastName)) ||
            (firstName != null && !CoreExtensions.IsValidAuthorName(firstName)) ||
            (middleName != null && !CoreExtensions.IsValidAuthorName(middleName)))
        {
            return (false, "ПІБ автора може містити лише літери, пробіли, дефіси, крапки та апострофи.", null, null, null, null);
        }

        return (true, string.Empty, lastName, firstName, middleName, pseudonym);
    }

    private static OperationResult? ValidateNamedInput(string? rawName, int maxLength, string emptyMsg, string tooLongMsg, out string trimmed)
    {
        trimmed = (rawName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
            return OperationResult.Failure(emptyMsg);
        if (trimmed.Length > maxLength)
            return OperationResult.Failure(tooLongMsg);
        return null;
    }

    public async Task<OperationResult> SaveBookAsync(int? bookId, BookSaveRequest req, string actorUsername)
    {
        string title = (req.Title ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(title))
            return OperationResult.Failure("Назва книги є обов'язковою.");
        if (title.Length > 250)
            return OperationResult.Failure("Назва книги не може перевищувати 250 символів.");
        int maxYear = CoreExtensions.GetKyivToday().Year;
        if (req.PublicationYear < 1450 || req.PublicationYear > maxYear)
            return OperationResult.Failure($"Рік видання має бути в межах 1450–{maxYear}.");
        if (req.Price < 0 || req.Price > 9_999_999.99m)
            return OperationResult.Failure("Вартість книги має бути в межах 0–9 999 999.99 грн.");
        if (req.PublisherId <= 0)
            return OperationResult.Failure("Необхідно обрати видавництво.");

        var distinctAuthorIds = (req.AuthorIds ?? new List<int>()).Where(id => id > 0).Distinct().ToList();
        if (distinctAuthorIds.Count == 0)
            return OperationResult.Failure("Необхідно обрати хоча б одного автора.");

        var distinctTagIds = (req.TagIds ?? new List<int>()).Where(id => id > 0).Distinct().ToList();

        var publisherExists = await _db.Publishers.AnyAsync(p => p.Id == req.PublisherId && !p.IsArchived);
        if (!publisherExists)
            return OperationResult.Failure("Обране видавництво не знайдено або воно перебуває в архіві.");

        var (coverOk, coverErr, coverBytes, coverMime) = ParseAndValidateCover(req.CoverBase64, req.CoverMime);
        if (!coverOk)
            return OperationResult.Failure(coverErr);

        var authors = await _db.Authors.Where(a => distinctAuthorIds.Contains(a.Id) && !a.IsArchived).ToListAsync();
        if (authors.Count != distinctAuthorIds.Count)
            return OperationResult.Failure("Одного або кількох обраних авторів не знайдено або вони перебувають в архіві.");

        if (!bookId.HasValue)
        {
            var tags = await _db.Tags.Where(t => distinctTagIds.Contains(t.Id) && !t.IsArchived).ToListAsync();
            if (tags.Count != distinctTagIds.Count)
                return OperationResult.Failure("Один або кілька обраних тегів не знайдено або вони перебувають в архіві.");

            var book = new Book
            {
                Title = title,
                PublicationYear = req.PublicationYear,
                Price = Math.Round(req.Price, 2),
                PublisherId = req.PublisherId,
                CoverImage = coverBytes,
                CoverMime = coverMime,
                Authors = authors,
                Tags = tags
            };
            _db.Books.Add(book);
            await _db.SaveChangesAsync();

            _db.AuditLogs.Add(new AuditLog
            {
                TableName = "books",
                RecordId = book.Id,
                Action = AuditActionType.Insert,
                ActorUsername = actorUsername,
                Details = $"Додано нову книгу «{book.Title}» ({book.PublicationYear})"
            });
            await _db.SaveChangesAsync();

            return OperationResult.Success("Книгу успішно створено.", book.Id);
        }
        else
        {
            var existing = await _db.Books
                .Include(b => b.Authors)
                .Include(b => b.Tags)
                .FirstOrDefaultAsync(b => b.Id == bookId.Value);

            if (existing == null)
                return OperationResult.Failure("Книгу не знайдено.");
            if (existing.IsArchived)
                return OperationResult.Failure("Неможливо редагувати архівовану книгу. Спершу відновіть її в налаштуваннях.");

            var existingTagIds = existing.Tags.Select(t => t.Id).ToHashSet();
            var tags = await _db.Tags
                .Where(t => distinctTagIds.Contains(t.Id) && (!t.IsArchived || existingTagIds.Contains(t.Id)))
                .ToListAsync();
            if (tags.Count != distinctTagIds.Count)
                return OperationResult.Failure("Один або кілька обраних тегів не знайдено або вони перебувають в архіві.");

            existing.Title = title;
            existing.PublicationYear = req.PublicationYear;
            existing.Price = Math.Round(req.Price, 2);
            existing.PublisherId = req.PublisherId;

            if (req.ClearCover)
            {
                existing.CoverImage = null;
                existing.CoverMime = null;
            }
            else if (coverBytes != null)
            {
                existing.CoverImage = coverBytes;
                existing.CoverMime = coverMime;
            }

            existing.Authors.Clear();
            foreach (var a in authors) existing.Authors.Add(a);

            existing.Tags.Clear();
            foreach (var t in tags) existing.Tags.Add(t);

            _db.AuditLogs.Add(new AuditLog
            {
                TableName = "books",
                RecordId = existing.Id,
                Action = AuditActionType.Update,
                ActorUsername = actorUsername,
                Details = $"Оновлено книгу «{existing.Title}»"
            });

            await _db.SaveChangesAsync();
            return OperationResult.Success("Зміни у книзі успішно збережено.", existing.Id);
        }
    }

    public async Task<OperationResult> AddPublisherAsync(string? name, string actorUsername)
    {
        if (ValidateNamedInput(name, 150, "Назва видавництва не може бути порожньою.", "Назва видавництва не може перевищувати 150 символів.", out var trimmed) is { } err)
            return err;

        var existing = await _db.Publishers.FirstOrDefaultAsync(p => p.Name.ToLower() == trimmed.ToLower());
        if (existing != null)
        {
            return existing.IsArchived
                ? OperationResult.Failure($"Видавництво «{existing.Name}» вже існує в архіві. Відновіть його в Налаштуваннях.")
                : OperationResult.Failure($"Видавництво «{existing.Name}» вже існує в базі даних.");
        }

        await using var tx = await _db.Database.BeginTransactionAsync();
        var pub = new Publisher { Name = trimmed };
        _db.Publishers.Add(pub);
        await _db.SaveChangesAsync();

        _db.AuditLogs.Add(new AuditLog
        {
            TableName = "publishers",
            RecordId = pub.Id,
            Action = AuditActionType.Insert,
            ActorUsername = actorUsername,
            Details = $"Додано нове видавництво «{pub.Name}»"
        });
        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return OperationResult.Success("Видавництво додано.", pub.Id);
    }

    public async Task<OperationResult> UpdatePublisherAsync(int publisherId, string? name, string actorUsername)
    {
        if (ValidateNamedInput(name, 150, "Назва видавництва не може бути порожньою.", "Назва видавництва не може перевищувати 150 символів.", out var trimmed) is { } err)
            return err;

        var pub = await _db.Publishers.FindAsync(publisherId);
        if (pub == null) return OperationResult.Failure("Видавництво не знайдено.");
        if (pub.IsArchived) return OperationResult.Failure("Неможливо редагувати архівоване видавництво. Спершу відновіть його.");

        var duplicate = await _db.Publishers.FirstOrDefaultAsync(p => p.Id != publisherId && p.Name.ToLower() == trimmed.ToLower());
        if (duplicate != null)
        {
            return duplicate.IsArchived
                ? OperationResult.Failure($"Видавництво «{duplicate.Name}» уже існує в архіві.")
                : OperationResult.Failure($"Видавництво «{duplicate.Name}» уже існує в базі даних.");
        }

        string oldName = pub.Name;
        pub.Name = trimmed;
        _db.AuditLogs.Add(new AuditLog
        {
            TableName = "publishers",
            RecordId = pub.Id,
            Action = AuditActionType.Update,
            ActorUsername = actorUsername,
            Details = $"Оновлено видавництво «{oldName}» -> «{pub.Name}»"
        });
        await _db.SaveChangesAsync();
        return OperationResult.Success("Видавництво оновлено.", pub.Id);
    }

    public async Task<OperationResult> AddAuthorAsync(CreateAuthorRequest req, string actorUsername)
    {
        var (ok, err, lastName, firstName, middleName, pseudonym) = NormalizeAndValidateAuthor(req);
        if (!ok) return OperationResult.Failure(err);

        await using var tx = await _db.Database.BeginTransactionAsync();
        var author = new Author
        {
            LastName = lastName,
            FirstName = firstName,
            MiddleName = middleName,
            Pseudonym = pseudonym
        };

        _db.Authors.Add(author);
        await _db.SaveChangesAsync();

        _db.AuditLogs.Add(new AuditLog
        {
            TableName = "authors",
            RecordId = author.Id,
            Action = AuditActionType.Insert,
            ActorUsername = actorUsername,
            Details = $"Додано нового автора «{author.DisplayName}»"
        });
        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return OperationResult.Success("Автора додано.", author.Id);
    }

    public async Task<OperationResult> UpdateAuthorAsync(int authorId, CreateAuthorRequest req, string actorUsername)
    {
        var (ok, err, lastName, firstName, middleName, pseudonym) = NormalizeAndValidateAuthor(req);
        if (!ok) return OperationResult.Failure(err);

        var author = await _db.Authors.FindAsync(authorId);
        if (author == null) return OperationResult.Failure("Автора не знайдено.");
        if (author.IsArchived) return OperationResult.Failure("Неможливо редагувати архівованого автора. Спершу відновіть його.");

        string oldName = author.DisplayName;
        author.LastName = lastName;
        author.FirstName = firstName;
        author.MiddleName = middleName;
        author.Pseudonym = pseudonym;

        _db.AuditLogs.Add(new AuditLog
        {
            TableName = "authors",
            RecordId = author.Id,
            Action = AuditActionType.Update,
            ActorUsername = actorUsername,
            Details = $"Оновлено автора «{oldName}» -> «{author.DisplayName}»"
        });
        await _db.SaveChangesAsync();
        return OperationResult.Success("Дані автора оновлено.", author.Id);
    }

    public async Task<OperationResult> AddTagAsync(string? name, string actorUsername)
    {
        if (ValidateNamedInput(name, 80, "Назва жанру/тегу не може бути порожньою.", "Назва жанру/тегу не може перевищувати 80 символів.", out var trimmed) is { } err)
            return err;

        var existing = await _db.Tags.FirstOrDefaultAsync(t => t.Name.ToLower() == trimmed.ToLower());
        if (existing != null)
        {
            return existing.IsArchived
                ? OperationResult.Failure($"Тег «{existing.Name}» вже існує в архіві. Відновіть його в Налаштуваннях.")
                : OperationResult.Failure($"Тег «{existing.Name}» вже існує.");
        }

        await using var tx = await _db.Database.BeginTransactionAsync();
        var tag = new Tag { Name = trimmed };
        _db.Tags.Add(tag);
        await _db.SaveChangesAsync();

        _db.AuditLogs.Add(new AuditLog
        {
            TableName = "tags",
            RecordId = tag.Id,
            Action = AuditActionType.Insert,
            ActorUsername = actorUsername,
            Details = $"Додано новий тег «{tag.Name}»"
        });
        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return OperationResult.Success("Тег додано.", tag.Id);
    }

    public async Task<OperationResult> UpdateTagAsync(int tagId, string? name, string actorUsername)
    {
        if (ValidateNamedInput(name, 80, "Назва жанру/тегу не може бути порожньою.", "Назва жанру/тегу не може перевищувати 80 символів.", out var trimmed) is { } err)
            return err;

        var tag = await _db.Tags.FindAsync(tagId);
        if (tag == null) return OperationResult.Failure("Тег не знайдено.");
        if (tag.IsArchived) return OperationResult.Failure("Неможливо редагувати архівований тег. Спершу відновіть його.");

        var duplicate = await _db.Tags.FirstOrDefaultAsync(t => t.Id != tagId && t.Name.ToLower() == trimmed.ToLower());
        if (duplicate != null)
        {
            return duplicate.IsArchived
                ? OperationResult.Failure($"Тег «{duplicate.Name}» уже існує в архіві.")
                : OperationResult.Failure($"Тег «{duplicate.Name}» уже існує.");
        }

        string oldName = tag.Name;
        tag.Name = trimmed;
        _db.AuditLogs.Add(new AuditLog
        {
            TableName = "tags",
            RecordId = tag.Id,
            Action = AuditActionType.Update,
            ActorUsername = actorUsername,
            Details = $"Оновлено тег «{oldName}» -> «{tag.Name}»"
        });
        await _db.SaveChangesAsync();
        return OperationResult.Success("Тег оновлено.", tag.Id);
    }

    public async Task<OperationResult> AddBookCopiesAsync(int bookId, AddCopiesRequest req, string actorUsername)
    {
        if (req.Quantity < 1 || req.Quantity > 100)
            return OperationResult.Failure("Кількість примірників має бути від 1 до 100.");
        if (req.InitialState < 0 || req.InitialState > 100)
            return OperationResult.Failure("Стан примірника має бути від 0 до 100.");
        var today = CoreExtensions.GetKyivToday();
        if (req.ArrivalDate < new DateOnly(1900, 1, 1) || req.ArrivalDate > today)
            return OperationResult.Failure("Дата надходження має бути в межах від 01.01.1900 до сьогоднішньої дати.");

        var book = await _db.Books
            .Include(b => b.Publisher)
            .Include(b => b.Authors)
            .FirstOrDefaultAsync(b => b.Id == bookId);

        if (book == null || book.IsArchived)
            return OperationResult.Failure("Книгу не знайдено або вона архівована.");
        if (book.Publisher.IsArchived)
            return OperationResult.Failure("Неможливо додати примірники: видавництво цієї книги перебуває в архіві.");
        if (book.Authors.Any(a => a.IsArchived))
            return OperationResult.Failure("Неможливо додати примірники: автор цієї книги перебуває в архіві.");
        if (req.ArrivalDate.Year < book.PublicationYear)
            return OperationResult.Failure($"Дата надходження не може бути ранішою за рік видання книги ({book.PublicationYear}).");

        await using var tx = await _db.Database.BeginTransactionAsync();
        var copies = new List<BookCopy>(req.Quantity);
        for (int i = 0; i < req.Quantity; i++)
        {
            copies.Add(new BookCopy
            {
                BookId = bookId,
                ArrivalDate = req.ArrivalDate,
                StateScore = req.InitialState,
                Status = BookCopyStatus.Available
            });
        }

        _db.BookCopies.AddRange(copies);
        await _db.SaveChangesAsync();

        string copyIdsLabel = copies.Count == 1
            ? $"№{copies[0].Id}"
            : $"№{copies[0].Id}–№{copies[^1].Id}";

        _db.AuditLogs.Add(new AuditLog
        {
            TableName = "book_copies",
            RecordId = copies.Count == 1 ? copies[0].Id : null,
            Action = AuditActionType.Insert,
            ActorUsername = actorUsername,
            Details = $"Оприбутковано {req.Quantity} прим. ({copyIdsLabel}) книги «{book.Title}» зі станом {req.InitialState}/100"
        });

        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return OperationResult.Success($"Додано {req.Quantity} примірник(ів) до книги «{book.Title}».");
    }
}
