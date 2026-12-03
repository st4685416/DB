using System.ComponentModel.DataAnnotations.Schema;
using NpgsqlTypes;

namespace LibSysWeb.Models;

public enum BookCopyStatus
{
    [PgName("available")]
    Available,
    [PgName("loaned")]
    Loaned,
    [PgName("lost")]
    Lost,
    [PgName("written_off")]
    WrittenOff
}

public enum StaffRole
{
    [PgName("admin")]
    Admin,
    [PgName("librarian")]
    Librarian
}

public enum AuditActionType
{
    [PgName("INSERT")]
    Insert,
    [PgName("UPDATE")]
    Update,
    [PgName("DELETE")]
    Delete,
    [PgName("ISSUE")]
    Issue,
    [PgName("RETURN")]
    Return,
    [PgName("LOSS")]
    Loss,
    [PgName("PAYMENT")]
    Payment,
    [PgName("ARCHIVE")]
    Archive,
    [PgName("RESTORE")]
    Restore,
    [PgName("WRITE_OFF")]
    WriteOff
}

public static class BookCopyStatusExtensions
{
    public static string ToLocalizedString(this BookCopyStatus status) => status switch
    {
        BookCopyStatus.Available => "Доступна",
        BookCopyStatus.Loaned => "На руках",
        BookCopyStatus.Lost => "Втрачена",
        BookCopyStatus.WrittenOff => "Списана",
        _ => "Невідомо"
    };

    public static string ToCode(this BookCopyStatus status) => status switch
    {
        BookCopyStatus.Available => "available",
        BookCopyStatus.Loaned => "loaned",
        BookCopyStatus.Lost => "lost",
        BookCopyStatus.WrittenOff => "written_off",
        _ => "unknown"
    };
}

public static class StaffAndAuditEnumExtensions
{
    /// <summary>Повертає PostgreSQL-значення enum <c>staff_role</c>.</summary>
    public static string ToCode(this StaffRole role) => role == StaffRole.Admin ? "admin" : "librarian";

    /// <summary>Повертає PostgreSQL-значення enum <c>audit_action_type</c>.</summary>
    public static string ToCode(this AuditActionType action) => action switch
    {
        AuditActionType.WriteOff => "WRITE_OFF",
        _ => action.ToString().ToUpperInvariant()
    };
}

public abstract class Person
{
    public int Id { get; set; }
    public string? LastName { get; set; }
    public string? FirstName { get; set; }
    public string? MiddleName { get; set; }

    [NotMapped]
    public string FullName => string.Join(" ",
        new[] { LastName, FirstName, MiddleName }.Where(s => !string.IsNullOrWhiteSpace(s)));
}

public class StaffUser
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public StaffRole Role { get; set; } = StaffRole.Librarian;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginAt { get; set; }
}

public class Publisher
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsArchived { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public virtual ICollection<Book> Books { get; set; } = new List<Book>();
}

public class Author : Person
{
    public string? Pseudonym { get; set; }
    public bool IsArchived { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public virtual ICollection<Book> Books { get; set; } = new List<Book>();

    [NotMapped]
    public string DisplayName
    {
        get
        {
            string fullName = FullName;
            if (!string.IsNullOrWhiteSpace(Pseudonym))
                return !string.IsNullOrWhiteSpace(fullName) ? $"{fullName} ({Pseudonym})" : Pseudonym;

            return string.IsNullOrWhiteSpace(fullName) ? "Невідомий автор" : fullName;
        }
    }
}

public class Tag
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsArchived { get; set; }

    public virtual ICollection<Book> Books { get; set; } = new List<Book>();
}

public class Book
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public short PublicationYear { get; set; }
    public decimal Price { get; set; }
    public int PublisherId { get; set; }
    public byte[]? CoverImage { get; set; }
    public string? CoverMime { get; set; }
    public bool IsArchived { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public virtual Publisher Publisher { get; set; } = null!;
    public virtual ICollection<Author> Authors { get; set; } = new List<Author>();
    public virtual ICollection<Tag> Tags { get; set; } = new List<Tag>();
    public virtual ICollection<BookCopy> BookCopies { get; set; } = new List<BookCopy>();
}

public class BookCopy
{
    public int Id { get; set; }
    public int BookId { get; set; }
    public DateOnly ArrivalDate { get; set; }
    public short StateScore { get; set; } = 100;
    public BookCopyStatus Status { get; set; } = BookCopyStatus.Available;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public virtual Book Book { get; set; } = null!;
    public virtual ICollection<Loan> Loans { get; set; } = new List<Loan>();
}

public class Reader : Person
{
    public string PassportNumber { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string? Email { get; set; }
    public DateOnly BirthDate { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public virtual ICollection<Loan> Loans { get; set; } = new List<Loan>();
}

public class Loan
{
    public int Id { get; set; }
    public int ReaderId { get; set; }
    public int BookCopyId { get; set; }
    public int? StaffUserId { get; set; }

    public DateTime IssueDate { get; set; }
    public DateOnly ExpectedReturnDate { get; set; }
    public DateTime? ActualReturnDate { get; set; }

    public bool IsLost { get; set; }
    public DateTime? PaymentDate { get; set; }
    public bool IsLossPaid { get; set; } = true;

    public decimal FixedPrice { get; set; }
    public decimal FixedPenaltyBaseAmount { get; set; }
    public decimal FixedPenaltyPercent { get; set; }

    public virtual Reader Reader { get; set; } = null!;
    public virtual BookCopy BookCopy { get; set; } = null!;
    public virtual StaffUser? StaffUser { get; set; }

    public decimal CalculateCurrentDebt()
    {
        if (IsLossPaid) return 0m;

        decimal dailyPenalty = FixedPenaltyBaseAmount + (FixedPrice * FixedPenaltyPercent);
        DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);
        int overdueDays;

        if (IsLost)
        {
            DateOnly endDate = PaymentDate.HasValue
                ? DateOnly.FromDateTime(PaymentDate.Value)
                : today;
            overdueDays = endDate.DayNumber - ExpectedReturnDate.DayNumber;
            if (overdueDays <= 0)
                return Math.Round(FixedPrice, 2);
            return Math.Round(FixedPrice + (overdueDays * dailyPenalty), 2);
        }

        if (ActualReturnDate.HasValue)
        {
            overdueDays = DateOnly.FromDateTime(ActualReturnDate.Value).DayNumber - ExpectedReturnDate.DayNumber;
            if (overdueDays <= 0)
                return 0m;
            return Math.Round(overdueDays * dailyPenalty, 2);
        }

        overdueDays = today.DayNumber - ExpectedReturnDate.DayNumber;
        if (overdueDays <= 0)
            return 0m;
        return Math.Round(overdueDays * dailyPenalty, 2);
    }
}

public class SystemSettings
{
    public int Id { get; set; } = 1;
    public int MaxBooksPerReader { get; set; } = 3;
    public int ShortLoanDays { get; set; } = 14;
    public int LongLoanDays { get; set; } = 28;
    public int BanDaysForShortLoan { get; set; } = 7;
    public decimal PenaltyBaseAmount { get; set; } = 1.00m;
    public decimal PenaltyPercent { get; set; } = 0.03m;
    public int NewBookAgeThreshold { get; set; } = 1;
    public int RareBookCopiesThreshold { get; set; } = 5;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class AuditLog
{
    public long Id { get; set; }
    public string TableName { get; set; } = string.Empty;
    public int? RecordId { get; set; }
    public AuditActionType Action { get; set; }
    public string ActorUsername { get; set; } = "system";
    public string Details { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
