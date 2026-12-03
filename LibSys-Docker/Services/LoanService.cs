using System.Data;
using LibSysWeb.Data;
using LibSysWeb.Models;
using Microsoft.EntityFrameworkCore;

namespace LibSysWeb.Services;

public class LoanService
{
    private readonly LibraryDbContext _db;

    public LoanService(LibraryDbContext db)
    {
        _db = db;
    }

    public async Task UpdateOverdueLoansForReaderAsync(int readerId)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var overdueLoans = await _db.Loans
            .Where(l => l.ReaderId == readerId
                        && l.ActualReturnDate == null
                        && !l.IsLost
                        && l.ExpectedReturnDate < today
                        && l.IsLossPaid)
            .ToListAsync();

        if (overdueLoans.Count == 0) return;

        foreach (var loan in overdueLoans)
            loan.IsLossPaid = false;

        await _db.SaveChangesAsync();
    }

    public async Task UpdateAllOverdueLoansAsync()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var overdueLoans = await _db.Loans
            .Where(l => l.ActualReturnDate == null
                        && !l.IsLost
                        && l.ExpectedReturnDate < today
                        && l.IsLossPaid)
            .ToListAsync();

        if (overdueLoans.Count == 0) return;

        foreach (var loan in overdueLoans)
            loan.IsLossPaid = false;

        await _db.SaveChangesAsync();
    }

    public async Task<IssueEligibilityDto> CheckIssueEligibilityAsync(int readerId)
    {
        await UpdateOverdueLoansForReaderAsync(readerId);

        var settings = await _db.SystemSettings.FirstOrDefaultAsync();
        if (settings == null)
            return new IssueEligibilityDto(false, "Системні налаштування не знайдено.");

        var readerExists = await _db.Readers.AnyAsync(r => r.Id == readerId);
        if (!readerExists)
            return new IssueEligibilityDto(false, "Читача не знайдено.");

        var loans = await _db.Loans
            .Where(l => l.ReaderId == readerId)
            .ToListAsync();

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (loans.Any(l => !l.IsLossPaid && (l.CalculateCurrentDebt() > 0 || l.IsLost)))
            return new IssueEligibilityDto(false, "Заборона видачі: наявна неоплачена заборгованість.");

        var activeLoans = loans.Where(l => l.ActualReturnDate == null && !l.IsLost).ToList();
        if (activeLoans.Any(l => l.ExpectedReturnDate < today))
            return new IssueEligibilityDto(false, "Заборона видачі: є прострочені та неповернуті книги.");

        if (activeLoans.Count >= settings.MaxBooksPerReader)
            return new IssueEligibilityDto(false, $"Досягнуто ліміту: у читача вже є максимальна кількість книг на руках ({settings.MaxBooksPerReader}).");

        return new IssueEligibilityDto(true, null);
    }

    public async Task<OperationResult> IssueBookAsync(int readerId, int bookCopyId, int? staffUserId)
    {
        await UpdateOverdueLoansForReaderAsync(readerId);

        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead);
        try
        {
            var settings = await _db.SystemSettings.FirstOrDefaultAsync();
            if (settings == null) return OperationResult.Failure("Системні налаштування не знайдено.");

            var reader = await _db.Readers.FindAsync(readerId);
            var bookCopy = await _db.BookCopies
                .Include(bc => bc.Book).ThenInclude(b => b.Publisher)
                .Include(bc => bc.Book).ThenInclude(b => b.Authors)
                .FirstOrDefaultAsync(bc => bc.Id == bookCopyId);

            if (reader == null || bookCopy == null)
                return OperationResult.Failure("Читача або примірник не знайдено.");

            if (bookCopy.Book.IsArchived)
                return OperationResult.Failure("Неможливо видати примірник архівованої книги.");
            if (bookCopy.Book.Publisher.IsArchived)
                return OperationResult.Failure("Неможливо видати книгу, видавництво якої перебуває в архіві.");
            if (bookCopy.Book.Authors.Any(a => a.IsArchived))
                return OperationResult.Failure("Неможливо видати книгу, автор якої перебуває в архіві.");

            if (bookCopy.Status != BookCopyStatus.Available)
                return OperationResult.Failure($"Примірник №{bookCopyId} недоступний для видачі (статус: {bookCopy.Status.ToLocalizedString()}).");

            var allReaderLoans = await _db.Loans
                .Where(l => l.ReaderId == readerId)
                .ToListAsync();

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            if (allReaderLoans.Any(l => !l.IsLossPaid && (l.CalculateCurrentDebt() > 0 || l.IsLost)))
                return OperationResult.Failure("Заборона видачі: наявна неоплачена заборгованість.");

            var activeLoans = allReaderLoans.Where(l => l.ActualReturnDate == null && !l.IsLost).ToList();
            if (activeLoans.Any(l => l.ExpectedReturnDate < today))
                return OperationResult.Failure("Заборона видачі: є прострочені та неповернуті книги.");

            if (activeLoans.Count >= settings.MaxBooksPerReader)
                return OperationResult.Failure($"Досягнуто ліміту: у читача вже є максимальна кількість книг на руках ({settings.MaxBooksPerReader}).");

            var banResult = await CheckTemporaryBanAsync(readerId, bookCopy.BookId, settings);
            if (!banResult.IsSuccess) return banResult;

            int loanDays = await CalculateLoanDaysAsync(bookCopy, settings);

            var loan = new Loan
            {
                ReaderId = readerId,
                BookCopyId = bookCopyId,
                StaffUserId = staffUserId,
                IssueDate = DateTime.UtcNow,
                ExpectedReturnDate = today.AddDays(loanDays),
                IsLossPaid = true,
                FixedPrice = bookCopy.Book.Price,
                FixedPenaltyBaseAmount = settings.PenaltyBaseAmount,
                FixedPenaltyPercent = settings.PenaltyPercent
            };

            bookCopy.Status = BookCopyStatus.Loaned;
            _db.Loans.Add(loan);
            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            return OperationResult.Success($"Книгу успішно видано на {loanDays} дн. (до {loan.ExpectedReturnDate:dd.MM.yyyy}).", loan.Id);
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            return OperationResult.Failure($"Помилка транзакції видачі: {ex.Message}");
        }
    }

    public async Task<OperationResult> ReturnBookAsync(int loanId, short newStateScore, int? staffUserId)
    {
        if (newStateScore < 0 || newStateScore > 100)
            return OperationResult.Failure("Оцінка стану примірника має бути в межах від 0 до 100.");

        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            var loan = await _db.Loans
                .Include(l => l.BookCopy).ThenInclude(bc => bc.Book).ThenInclude(b => b.Publisher)
                .Include(l => l.BookCopy).ThenInclude(bc => bc.Book).ThenInclude(b => b.Authors)
                .FirstOrDefaultAsync(l => l.Id == loanId);

            if (loan == null) return OperationResult.Failure("Видачу не знайдено.");
            if (loan.ActualReturnDate != null) return OperationResult.Failure("Цю книгу вже повернуто.");
            if (loan.IsLost) return OperationResult.Failure("Неможливо повернути книгу, яка вважається втраченою.");

            var nowUtc = DateTime.UtcNow;
            var today = DateOnly.FromDateTime(nowUtc);

            bool isEditionArchived = loan.BookCopy.Book.IsArchived
                || loan.BookCopy.Book.Publisher.IsArchived
                || loan.BookCopy.Book.Authors.Any(a => a.IsArchived);

            loan.StaffUserId = staffUserId ?? loan.StaffUserId;
            loan.ActualReturnDate = nowUtc;
            loan.BookCopy.Status = BookCopyStatus.Available;
            loan.BookCopy.StateScore = newStateScore;

            bool isLate = today > loan.ExpectedReturnDate;
            loan.IsLossPaid = !isLate;

            await _db.SaveChangesAsync();

            if (isEditionArchived)
            {
                string actor = "system";
                if (staffUserId.HasValue)
                {
                    var staff = await _db.StaffUsers.FindAsync(staffUserId.Value);
                    if (staff != null) actor = staff.Username;
                }
                loan.BookCopy.Status = BookCopyStatus.WrittenOff;
                _db.AuditLogs.Add(new AuditLog
                {
                    TableName = "book_copies",
                    RecordId = loan.BookCopyId,
                    Action = AuditActionType.WriteOff,
                    ActorUsername = actor,
                    Details = $"Автоматично списано примірник №{loan.BookCopyId} книги «{loan.BookCopy.Book.Title}» після повернення (видання в архіві)"
                });
                await _db.SaveChangesAsync();
            }

            await tx.CommitAsync();

            string baseMsg = isLate
                ? $"Книгу повернуто із запізненням. Нараховано штраф {loan.CalculateCurrentDebt():0.00} грн."
                : "Книгу успішно повернуто вчасно.";
            if (isEditionArchived)
                baseMsg += " Оскільки видання перебуває в архіві, примірник автоматично списано.";

            return OperationResult.Success(baseMsg);
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            return OperationResult.Failure($"Помилка повернення: {ex.Message}");
        }
    }

    public async Task<OperationResult> ReportLossAsync(int loanId, int? staffUserId)
    {
        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            var loan = await _db.Loans
                .Include(l => l.BookCopy)
                .FirstOrDefaultAsync(l => l.Id == loanId);

            if (loan == null) return OperationResult.Failure("Видачу не знайдено.");
            if (loan.IsLost) return OperationResult.Failure("Ця книга вже вважається втраченою.");
            if (loan.ActualReturnDate != null)
                return OperationResult.Failure("Неможливо зафіксувати втрату книги, яку вже повернули.");

            loan.StaffUserId = staffUserId ?? loan.StaffUserId;
            loan.IsLost = true;
            loan.BookCopy.Status = BookCopyStatus.Lost;
            loan.IsLossPaid = false;

            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            return OperationResult.Success($"Втрату зафіксовано. Читачу нараховано борг {loan.CalculateCurrentDebt():0.00} грн.");
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            return OperationResult.Failure($"Помилка фіксації втрати: {ex.Message}");
        }
    }

    public async Task<OperationResult> PayDebtAsync(int loanId, int? staffUserId)
    {
        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            var loan = await _db.Loans.FirstOrDefaultAsync(l => l.Id == loanId);
            if (loan == null) return OperationResult.Failure("Видачу не знайдено.");
            if (loan.IsLossPaid) return OperationResult.Failure("Борг за цією операцією вже сплачено або він відсутній.");
            if (!loan.IsLost && loan.ActualReturnDate == null)
                return OperationResult.Failure("Спершу поверніть книгу або зафіксуйте її втрату.");

            decimal amount = loan.CalculateCurrentDebt();
            loan.StaffUserId = staffUserId ?? loan.StaffUserId;
            loan.IsLossPaid = true;
            loan.PaymentDate = DateTime.UtcNow;

            if (loan.IsLost && loan.ActualReturnDate == null)
                loan.ActualReturnDate = DateTime.UtcNow;

            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            return OperationResult.Success($"Борг у сумі {amount:0.00} грн успішно погашено.");
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            return OperationResult.Failure($"Помилка оплати боргу: {ex.Message}");
        }
    }

    public async Task<OperationResult> WriteOffCopyAsync(int copyId, string actorUsername)
    {
        var copy = await _db.BookCopies.Include(bc => bc.Book).FirstOrDefaultAsync(bc => bc.Id == copyId);
        if (copy == null)
            return OperationResult.Failure("Примірник не знайдено.");
        if (copy.Status == BookCopyStatus.Loaned)
            return OperationResult.Failure("Не можна списати примірник, який зараз перебуває на руках у читача!");
        if (copy.Status == BookCopyStatus.WrittenOff)
            return OperationResult.Failure("Цей примірник уже списано.");

        copy.Status = BookCopyStatus.WrittenOff;
        _db.AuditLogs.Add(new AuditLog
        {
            TableName = "book_copies",
            RecordId = copyId,
            Action = AuditActionType.WriteOff,
            ActorUsername = actorUsername,
            Details = $"Списано інвентарний примірник №{copyId} книги «{copy.Book.Title}»"
        });

        await _db.SaveChangesAsync();
        return OperationResult.Success($"Примірник №{copyId} успішно списано.");
    }

    private async Task<OperationResult> CheckTemporaryBanAsync(int readerId, int bookId, SystemSettings settings)
    {
        var banThresholdDate = DateTime.UtcNow.AddDays(-settings.BanDaysForShortLoan);
        var recentLoans = await _db.Loans
            .Include(l => l.BookCopy)
            .Where(l => l.ReaderId == readerId
                        && l.BookCopy.BookId == bookId
                        && l.ActualReturnDate != null
                        && l.ActualReturnDate >= banThresholdDate)
            .ToListAsync();

        var shortLoan = recentLoans.FirstOrDefault(l =>
            (l.ExpectedReturnDate.DayNumber - DateOnly.FromDateTime(l.IssueDate).DayNumber) <= settings.ShortLoanDays);

        if (shortLoan?.ActualReturnDate != null)
        {
            var banEndDate = shortLoan.ActualReturnDate.Value.AddDays(settings.BanDaysForShortLoan);
            int daysLeft = (int)Math.Ceiling((banEndDate - DateTime.UtcNow).TotalDays);
            if (daysLeft > 0)
                return OperationResult.Failure($"Діє тимчасова заборона на повторне отримання цієї книги ще {daysLeft} дн.");
        }

        return OperationResult.Success();
    }

    private async Task<int> CalculateLoanDaysAsync(BookCopy copy, SystemSettings settings)
    {
        int bookAge = DateTime.UtcNow.Year - copy.Book.PublicationYear;
        int totalCopies = await _db.BookCopies.CountAsync(bc =>
            bc.BookId == copy.BookId && bc.Status != BookCopyStatus.WrittenOff);

        if (bookAge <= settings.NewBookAgeThreshold && totalCopies < settings.RareBookCopiesThreshold)
            return settings.ShortLoanDays;

        return settings.LongLoanDays;
    }
}
