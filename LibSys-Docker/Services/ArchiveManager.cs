using LibSysWeb.Data;
using LibSysWeb.Models;
using Microsoft.EntityFrameworkCore;

namespace LibSysWeb.Services;

public class ArchiveImpact
{
    public string Message { get; set; } = "";
    public bool IsDestructive { get; set; }
    public int BooksToDelete { get; set; }
    public int BooksToArchive { get; set; }
    public int CopiesToWriteOff { get; set; }
    public int LoanedCopiesRemaining { get; set; }
}

public class RestoreImpact
{
    public bool RequiresConfirmation { get; set; }
    public string Message { get; set; } = "";
    public int BooksToCascadeRestore { get; set; }
}

public class ArchiveManager
{
    private readonly LibraryDbContext _db;

    public ArchiveManager(LibraryDbContext db)
    {
        _db = db;
    }

    private static (int booksToDelete, int booksToArchive, int availableToWriteOff, int loanedRemaining) SummarizeBooksImpact(IEnumerable<Book> books)
    {
        int booksToDelete = 0, booksToArchive = 0, availableToWriteOff = 0, loanedRemaining = 0;
        foreach (var book in books)
        {
            if (!book.BookCopies.Any())
            {
                booksToDelete++;
                continue;
            }

            if (!book.IsArchived)
                booksToArchive++;

            availableToWriteOff += book.BookCopies.Count(c => c.Status == BookCopyStatus.Available);
            loanedRemaining += book.BookCopies.Count(c => c.Status == BookCopyStatus.Loaned);
        }

        return (booksToDelete, booksToArchive, availableToWriteOff, loanedRemaining);
    }

    private void ArchiveBooksCollection(IEnumerable<Book> books)
    {
        foreach (var book in books.ToList())
        {
            if (!book.BookCopies.Any())
            {
                book.Authors.Clear();
                book.Tags.Clear();
                _db.Books.Remove(book);
                continue;
            }

            book.IsArchived = true;
            foreach (var copy in book.BookCopies.Where(c => c.Status == BookCopyStatus.Available))
            {
                copy.Status = BookCopyStatus.WrittenOff;
            }
        }
    }

    private static string BuildCollectionArchiveMessage(string header, int booksToDelete, int booksToArchive, int availableToWriteOff, int loanedRemaining, string emptyMsg)
    {
        if (booksToDelete == 0 && booksToArchive == 0 && availableToWriteOff == 0 && loanedRemaining == 0)
            return $"{header} {emptyMsg}";

        var parts = new List<string>();
        if (booksToDelete > 0) parts.Add($"книг без примірників до видалення — {booksToDelete}");
        if (booksToArchive > 0) parts.Add($"книг до архівації — {booksToArchive}");
        if (availableToWriteOff > 0) parts.Add($"доступних примірників до списання — {availableToWriteOff}");
        if (loanedRemaining > 0)
            parts.Add($"примірників на руках у читачів — {loanedRemaining} (залишаться активними до повернення, після повернення будуть автоматично списані, нова видача заблокована)");

        return $"{header} {string.Join("; ", parts)}.";
    }

    public async Task<ArchiveImpact> GetAuthorArchiveImpactAsync(int authorId)
    {
        var author = await _db.Authors
            .Include(a => a.Books).ThenInclude(b => b.BookCopies)
            .FirstOrDefaultAsync(a => a.Id == authorId);

        if (author == null) return new ArchiveImpact { Message = "Автора не знайдено." };

        var (booksToDelete, booksToArchive, availableToWriteOff, loanedRemaining) = SummarizeBooksImpact(author.Books);
        string msg = BuildCollectionArchiveMessage(
            $"Архівація автора «{author.DisplayName}»:",
            booksToDelete, booksToArchive, availableToWriteOff, loanedRemaining,
            "у автора немає книг, його буде повністю видалено.");

        return new ArchiveImpact
        {
            Message = msg,
            IsDestructive = booksToDelete > 0 || availableToWriteOff > 0,
            BooksToDelete = booksToDelete,
            BooksToArchive = booksToArchive,
            CopiesToWriteOff = availableToWriteOff,
            LoanedCopiesRemaining = loanedRemaining
        };
    }

    public async Task<OperationResult> ArchiveAuthorAsync(int authorId, bool confirmed, string actorUsername)
    {
        if (!confirmed)
        {
            var impact = await GetAuthorArchiveImpactAsync(authorId);
            return OperationResult.Failure(impact.Message);
        }

        var author = await _db.Authors
            .Include(a => a.Books).ThenInclude(b => b.Authors)
            .Include(a => a.Books).ThenInclude(b => b.Tags)
            .Include(a => a.Books).ThenInclude(b => b.BookCopies)
            .FirstOrDefaultAsync(a => a.Id == authorId);

        if (author == null) return OperationResult.Failure("Автора не знайдено.");
        if (author.IsArchived) return OperationResult.Failure("Автор уже перебуває в архіві.");

        int loanedCount = author.Books.Sum(b => b.BookCopies.Count(c => c.Status == BookCopyStatus.Loaned));
        bool keepAuthorArchived = author.Books.Any(b => b.BookCopies.Any());

        ArchiveBooksCollection(author.Books);

        if (keepAuthorArchived)
            author.IsArchived = true;
        else
            _db.Authors.Remove(author);

        _db.AuditLogs.Add(new AuditLog
        {
            TableName = "authors",
            RecordId = authorId,
            Action = keepAuthorArchived ? AuditActionType.Archive : AuditActionType.Delete,
            ActorUsername = actorUsername,
            Details = !keepAuthorArchived
                ? $"Остаточно видалено автора «{author.DisplayName}»"
                : loanedCount > 0
                    ? $"Архівовано автора «{author.DisplayName}» (примірників на руках до повернення: {loanedCount})"
                    : $"Архівовано автора «{author.DisplayName}»"
        });

        await _db.SaveChangesAsync();
        return OperationResult.Success(loanedCount > 0
            ? $"Автора «{author.DisplayName}» архівовано. Примірники на руках ({loanedCount} шт.) буде списано після повернення."
            : "Операцію архівації автора виконано успішно.");
    }

    public async Task<ArchiveImpact> GetPublisherArchiveImpactAsync(int publisherId)
    {
        var publisher = await _db.Publishers
            .Include(p => p.Books).ThenInclude(b => b.BookCopies)
            .FirstOrDefaultAsync(p => p.Id == publisherId);

        if (publisher == null) return new ArchiveImpact { Message = "Видавництво не знайдено." };

        var (booksToDelete, booksToArchive, availableToWriteOff, loanedRemaining) = SummarizeBooksImpact(publisher.Books);
        string msg = BuildCollectionArchiveMessage(
            $"Архівація видавництва «{publisher.Name}»:",
            booksToDelete, booksToArchive, availableToWriteOff, loanedRemaining,
            "немає книг, видавництво буде остаточно видалено.");

        return new ArchiveImpact
        {
            Message = msg,
            IsDestructive = booksToDelete > 0 || availableToWriteOff > 0,
            BooksToDelete = booksToDelete,
            BooksToArchive = booksToArchive,
            CopiesToWriteOff = availableToWriteOff,
            LoanedCopiesRemaining = loanedRemaining
        };
    }

    public async Task<OperationResult> ArchivePublisherAsync(int publisherId, bool confirmed, string actorUsername)
    {
        if (!confirmed)
        {
            var impact = await GetPublisherArchiveImpactAsync(publisherId);
            return OperationResult.Failure(impact.Message);
        }

        var publisher = await _db.Publishers
            .Include(p => p.Books).ThenInclude(b => b.Authors)
            .Include(p => p.Books).ThenInclude(b => b.Tags)
            .Include(p => p.Books).ThenInclude(b => b.BookCopies)
            .FirstOrDefaultAsync(p => p.Id == publisherId);

        if (publisher == null) return OperationResult.Failure("Видавництво не знайдено.");
        if (publisher.IsArchived) return OperationResult.Failure("Видавництво вже перебуває в архіві.");

        int loanedCount = publisher.Books.Sum(b => b.BookCopies.Count(c => c.Status == BookCopyStatus.Loaned));
        bool keepPublisherArchived = publisher.Books.Any(b => b.BookCopies.Any());

        ArchiveBooksCollection(publisher.Books);

        if (keepPublisherArchived)
            publisher.IsArchived = true;
        else
            _db.Publishers.Remove(publisher);

        _db.AuditLogs.Add(new AuditLog
        {
            TableName = "publishers",
            RecordId = publisherId,
            Action = keepPublisherArchived ? AuditActionType.Archive : AuditActionType.Delete,
            ActorUsername = actorUsername,
            Details = !keepPublisherArchived
                ? $"Остаточно видалено видавництво «{publisher.Name}»"
                : loanedCount > 0
                    ? $"Архівовано видавництво «{publisher.Name}» (примірників на руках до повернення: {loanedCount})"
                    : $"Архівовано видавництво «{publisher.Name}»"
        });

        await _db.SaveChangesAsync();
        return OperationResult.Success(loanedCount > 0
            ? $"Видавництво «{publisher.Name}» архівовано. Примірники на руках ({loanedCount} шт.) буде списано після повернення."
            : "Операцію архівації видавництва виконано успішно.");
    }

    public async Task<ArchiveImpact> GetTagArchiveImpactAsync(int tagId)
    {
        var tag = await _db.Tags.Include(t => t.Books).FirstOrDefaultAsync(t => t.Id == tagId);
        if (tag == null) return new ArchiveImpact { Message = "Тег не знайдено." };

        return tag.Books.Count > 0
            ? new ArchiveImpact
            {
                Message = $"Тег «{tag.Name}» використовується у {tag.Books.Count} книгах, тому його буде переведено до архіву (зникне зі списку для нових книг).",
                IsDestructive = false
            }
            : new ArchiveImpact
            {
                Message = $"Тег «{tag.Name}» не використовується в жодній книзі, тому його буде остаточно видалено.",
                IsDestructive = true
            };
    }

    public async Task<OperationResult> ArchiveTagAsync(int tagId, bool confirmed, string actorUsername)
    {
        if (!confirmed)
        {
            var impact = await GetTagArchiveImpactAsync(tagId);
            return OperationResult.Failure(impact.Message);
        }

        var tag = await _db.Tags.Include(t => t.Books).FirstOrDefaultAsync(t => t.Id == tagId);
        if (tag == null) return OperationResult.Failure("Тег не знайдено.");
        if (tag.IsArchived) return OperationResult.Failure("Тег уже перебуває в архіві.");

        bool isTagDeleted = !tag.Books.Any();
        if (isTagDeleted)
            _db.Tags.Remove(tag);
        else
            tag.IsArchived = true;

        _db.AuditLogs.Add(new AuditLog
        {
            TableName = "tags",
            RecordId = tagId,
            Action = isTagDeleted ? AuditActionType.Delete : AuditActionType.Archive,
            ActorUsername = actorUsername,
            Details = isTagDeleted
                ? $"Остаточно видалено тег «{tag.Name}»"
                : $"Архівовано тег «{tag.Name}»"
        });

        await _db.SaveChangesAsync();
        return OperationResult.Success("Операцію з тегом виконано.");
    }

    public async Task<ArchiveImpact> GetBookArchiveImpactAsync(int bookId)
    {
        var book = await _db.Books.Include(b => b.BookCopies).FirstOrDefaultAsync(b => b.Id == bookId);
        if (book == null) return new ArchiveImpact { Message = "Книгу не знайдено." };

        if (!book.BookCopies.Any())
        {
            return new ArchiveImpact
            {
                Message = $"Книга «{book.Title}» не має примірників, тому її буде остаточно видалено.",
                BooksToDelete = 1,
                IsDestructive = true
            };
        }

        int availableToWriteOff = book.BookCopies.Count(c => c.Status == BookCopyStatus.Available);
        int loanedRemaining = book.BookCopies.Count(c => c.Status == BookCopyStatus.Loaned);

        var notes = new List<string>();
        if (availableToWriteOff > 0) notes.Add($"доступних примірників буде списано — {availableToWriteOff}");
        if (loanedRemaining > 0) notes.Add($"на руках у читачів — {loanedRemaining} (залишаться активними до повернення, потім автоматично спишуться)");

        string details = notes.Count > 0 ? string.Join("; ", notes) : "усі наявні примірники вже списані або втрачені";
        return new ArchiveImpact
        {
            Message = $"Книгу «{book.Title}» буде переміщено до архіву ({details}).",
            BooksToArchive = 1,
            CopiesToWriteOff = availableToWriteOff,
            LoanedCopiesRemaining = loanedRemaining,
            IsDestructive = true
        };
    }

    public async Task<OperationResult> ArchiveBookAsync(int bookId, bool confirmed, string actorUsername)
    {
        if (!confirmed)
        {
            var impact = await GetBookArchiveImpactAsync(bookId);
            return OperationResult.Failure(impact.Message);
        }

        var book = await _db.Books
            .Include(b => b.Authors)
            .Include(b => b.Tags)
            .Include(b => b.BookCopies)
            .FirstOrDefaultAsync(b => b.Id == bookId);

        if (book == null) return OperationResult.Failure("Книгу не знайдено.");
        if (book.IsArchived) return OperationResult.Failure("Книга вже перебуває в архіві.");

        bool isBookDeleted = !book.BookCopies.Any();
        int loanedCount = book.BookCopies.Count(c => c.Status == BookCopyStatus.Loaned);
        ArchiveBooksCollection(new[] { book });

        _db.AuditLogs.Add(new AuditLog
        {
            TableName = "books",
            RecordId = bookId,
            Action = isBookDeleted ? AuditActionType.Delete : AuditActionType.Archive,
            ActorUsername = actorUsername,
            Details = isBookDeleted
                ? $"Остаточно видалено книгу «{book.Title}» (без примірників)"
                : loanedCount > 0
                    ? $"Архівовано книгу «{book.Title}» (примірників на руках до повернення: {loanedCount})"
                    : $"Архівовано книгу «{book.Title}»"
        });

        await _db.SaveChangesAsync();
        return OperationResult.Success(loanedCount > 0
            ? $"Книгу «{book.Title}» архівовано. Примірники на руках ({loanedCount} шт.) буде списано після повернення."
            : "Книгу успішно архівовано/видалено.");
    }

    public async Task<RestoreImpact> GetRestoreImpactAsync(string type, int id)
    {
        if (!type.Equals("books", StringComparison.OrdinalIgnoreCase))
            return new RestoreImpact { RequiresConfirmation = false };

        var book = await _db.Books
            .Include(b => b.Publisher)
            .Include(b => b.Authors)
            .FirstOrDefaultAsync(b => b.Id == id);
        if (book == null) return new RestoreImpact { Message = "Книгу не знайдено." };

        var deps = new List<string>();
        if (book.Publisher.IsArchived) deps.Add($"видавництво «{book.Publisher.Name}»");
        var archivedAuthors = book.Authors.Where(a => a.IsArchived).ToList();
        if (archivedAuthors.Any())
            deps.Add($"авторів: {string.Join(", ", archivedAuthors.Select(a => a.DisplayName))}");

        if (deps.Count == 0)
            return new RestoreImpact { RequiresConfirmation = false };

        return new RestoreImpact
        {
            RequiresConfirmation = true,
            Message = $"Для відновлення книги «{book.Title}» потрібно також відновити з архіву: {string.Join("; ", deps)}. Виконати каскадне відновлення?"
        };
    }

    public async Task<OperationResult> RestoreBookAsync(int bookId, bool cascade, string actorUsername)
    {
        var book = await _db.Books
            .Include(b => b.Publisher)
            .Include(b => b.Authors)
            .FirstOrDefaultAsync(b => b.Id == bookId);

        if (book == null) return OperationResult.Failure("Книгу не знайдено.");
        if (!book.IsArchived) return OperationResult.Failure("Книга не перебуває в архіві.");

        var archivedAuthors = book.Authors.Where(a => a.IsArchived).ToList();
        if ((book.Publisher.IsArchived || archivedAuthors.Any()) && !cascade)
        {
            var reasons = new List<string>();
            if (book.Publisher.IsArchived) reasons.Add($"видавництво «{book.Publisher.Name}» в архіві");
            if (archivedAuthors.Any()) reasons.Add($"автори в архіві: {string.Join(", ", archivedAuthors.Select(a => a.DisplayName))}");
            return OperationResult.Failure($"Неможливо відновити книгу «{book.Title}»: {string.Join("; ", reasons)}. Підтвердіть каскадне відновлення.");
        }

        var restoredDeps = new List<string>();
        if (book.Publisher.IsArchived)
        {
            book.Publisher.IsArchived = false;
            restoredDeps.Add($"видавництво «{book.Publisher.Name}»");
            _db.AuditLogs.Add(new AuditLog
            {
                TableName = "publishers",
                RecordId = book.PublisherId,
                Action = AuditActionType.Restore,
                ActorUsername = actorUsername,
                Details = $"Каскадно відновлено видавництво «{book.Publisher.Name}» разом із книгою «{book.Title}»"
            });
        }

        foreach (var author in archivedAuthors)
        {
            author.IsArchived = false;
            restoredDeps.Add($"автор «{author.DisplayName}»");
            _db.AuditLogs.Add(new AuditLog
            {
                TableName = "authors",
                RecordId = author.Id,
                Action = AuditActionType.Restore,
                ActorUsername = actorUsername,
                Details = $"Каскадно відновлено автора «{author.DisplayName}» разом із книгою «{book.Title}»"
            });
        }

        book.IsArchived = false;
        _db.AuditLogs.Add(new AuditLog
        {
            TableName = "books",
            RecordId = bookId,
            Action = AuditActionType.Restore,
            ActorUsername = actorUsername,
            Details = restoredDeps.Count > 0
                ? $"Каскадно відновлено книгу «{book.Title}» (також відновлено: {string.Join(", ", restoredDeps)})"
                : $"Відновлено книгу «{book.Title}» з архіву"
        });

        await _db.SaveChangesAsync();
        string msg = restoredDeps.Count > 0
            ? $"Книгу «{book.Title}» та залежні записи ({string.Join(", ", restoredDeps)}) відновлено. Для поповнення фонду додайте нові примірники."
            : $"Книгу «{book.Title}» відновлено. Для поповнення фонду додайте нові примірники.";
        return OperationResult.Success(msg);
    }

    public async Task<OperationResult> RestoreAuthorAsync(int authorId, string actorUsername)
    {
        var author = await _db.Authors.FindAsync(authorId);
        if (author == null) return OperationResult.Failure("Автора не знайдено.");
        if (!author.IsArchived) return OperationResult.Failure("Автор не перебуває в архіві.");

        author.IsArchived = false;
        _db.AuditLogs.Add(new AuditLog
        {
            TableName = "authors",
            RecordId = authorId,
            Action = AuditActionType.Restore,
            ActorUsername = actorUsername,
            Details = $"Відновлено автора «{author.DisplayName}» з архіву"
        });

        await _db.SaveChangesAsync();
        return OperationResult.Success($"Автора «{author.DisplayName}» успішно відновлено.");
    }

    public async Task<OperationResult> RestorePublisherAsync(int publisherId, string actorUsername)
    {
        var publisher = await _db.Publishers.FindAsync(publisherId);
        if (publisher == null) return OperationResult.Failure("Видавництво не знайдено.");
        if (!publisher.IsArchived) return OperationResult.Failure("Видавництво не перебуває в архіві.");

        publisher.IsArchived = false;
        _db.AuditLogs.Add(new AuditLog
        {
            TableName = "publishers",
            RecordId = publisherId,
            Action = AuditActionType.Restore,
            ActorUsername = actorUsername,
            Details = $"Відновлено видавництво «{publisher.Name}» з архіву"
        });

        await _db.SaveChangesAsync();
        return OperationResult.Success($"Видавництво «{publisher.Name}» успішно відновлено.");
    }

    public async Task<OperationResult> RestoreTagAsync(int tagId, string actorUsername)
    {
        var tag = await _db.Tags.FindAsync(tagId);
        if (tag == null) return OperationResult.Failure("Тег не знайдено.");
        if (!tag.IsArchived) return OperationResult.Failure("Тег не перебуває в архіві.");

        tag.IsArchived = false;
        _db.AuditLogs.Add(new AuditLog
        {
            TableName = "tags",
            RecordId = tagId,
            Action = AuditActionType.Restore,
            ActorUsername = actorUsername,
            Details = $"Відновлено тег «{tag.Name}» з архіву"
        });

        await _db.SaveChangesAsync();
        return OperationResult.Success($"Тег «{tag.Name}» успішно відновлено.");
    }
}
