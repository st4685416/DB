namespace LibSysWeb.Models;

public enum CatalogSortOption
{
    TitleAsc = 0,
    TitleDesc = 1,
    PublisherAsc = 2,
    PublisherDesc = 3,
    YearNewest = 4,
    YearOldest = 5
}

public enum InventorySortOption
{
    StateWorst = 0,
    StateBest = 1,
    DateNewest = 2,
    DateOldest = 3
}

public record LoginRequest(string Username, string Password);

public record StaffUserDto(int Id, string Username, string FullName, string Role, DateTime? LastLoginAt);

public class CatalogItemDto
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Publisher { get; set; } = string.Empty;
    public int PublisherId { get; set; }
    public int PublicationYear { get; set; }
    public decimal Price { get; set; }
    public string Authors { get; set; } = string.Empty;
    public string Tags { get; set; } = string.Empty;
    public int TotalCopies { get; set; }
    public int AvailableCopies { get; set; }
    public bool HasCover { get; set; }
}

public class BookDetailsDto
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public int PublicationYear { get; set; }
    public decimal Price { get; set; }
    public int PublisherId { get; set; }
    public List<int> AuthorIds { get; set; } = new();
    public List<int> TagIds { get; set; } = new();
    public List<DictionaryItemDto> ArchivedAttachedTags { get; set; } = new();
    public bool HasCover { get; set; }
}

public class BookSaveRequest
{
    public string Title { get; set; } = string.Empty;
    public short PublicationYear { get; set; }
    public decimal Price { get; set; }
    public int PublisherId { get; set; }
    public List<int> AuthorIds { get; set; } = new();
    public List<int> TagIds { get; set; } = new();
    public string? CoverBase64 { get; set; }
    public string? CoverMime { get; set; }
    public bool ClearCover { get; set; }
}

public class AddCopiesRequest
{
    public int Quantity { get; set; } = 1;
    public short InitialState { get; set; } = 100;
    public DateOnly ArrivalDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
}

public class InventoryItemDto
{
    public int BookId { get; set; }
    public int CopyId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Authors { get; set; } = string.Empty;
    public string Publisher { get; set; } = string.Empty;
    public int PublicationYear { get; set; }
    public int StateScore { get; set; }
    public string StatusCode { get; set; } = string.Empty;
    public string StatusLabel { get; set; } = string.Empty;
    public string ArrivalDate { get; set; } = string.Empty;
    public bool IsBookArchived { get; set; }
}

public class ReaderItemDto
{
    public int Id { get; set; }
    public string LastName { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string MiddleName { get; set; } = "—";
    public string BirthDate { get; set; } = string.Empty;
    public string PassportNumber { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Email { get; set; } = "—";
    public decimal TotalDebt { get; set; }
    public int ActiveLoansCount { get; set; }
}

public class ReaderSaveRequest
{
    public string LastName { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string? MiddleName { get; set; }
    public string PassportNumber { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string? Email { get; set; }
    public DateOnly BirthDate { get; set; }
}

public class ReaderProfileDto
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string? MiddleName { get; set; }
    public string PassportNumber { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string BirthDate { get; set; } = string.Empty;
    public string BirthDateIso { get; set; } = string.Empty;
    public decimal TotalDebt { get; set; }
    public int ActiveLoansCount { get; set; }
    public List<ReaderLoanDto> Loans { get; set; } = new();
    public List<UnpaidDebtDto> UnpaidDebts { get; set; } = new();
}

public class ReaderLoanDto
{
    public int LoanId { get; set; }
    public string BookTitle { get; set; } = string.Empty;
    public int CopyId { get; set; }
    public short CopyStateScore { get; set; }
    public string IssueDate { get; set; } = string.Empty;
    public string ExpectedReturnDate { get; set; } = string.Empty;
    public string? ActualReturnDate { get; set; }
    public bool IsLost { get; set; }
    public bool IsReturned { get; set; }
    public bool IsOverdue { get; set; }
    public bool IsLossPaid { get; set; }
    public decimal CurrentDebt { get; set; }
    public string StatusCode { get; set; } = string.Empty;
    public string StatusLabel { get; set; } = string.Empty;
}

public class UnpaidDebtDto
{
    public int LoanId { get; set; }
    public string BookTitle { get; set; } = string.Empty;
    public int CopyId { get; set; }
    public string StatusLabel { get; set; } = string.Empty;
    public decimal DebtAmount { get; set; }
    public bool IsPayable { get; set; }
}

public class AvailableCopyDto
{
    public int CopyId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Authors { get; set; } = string.Empty;
    public string Publisher { get; set; } = string.Empty;
    public int PublicationYear { get; set; }
    public int StateScore { get; set; }
}

public class JournalItemDto
{
    public int LoanId { get; set; }
    public string Date { get; set; } = string.Empty;
    public DateTime DateValue { get; set; }
    public string BookTitle { get; set; } = string.Empty;
    public string Authors { get; set; } = string.Empty;
    public int CopyId { get; set; }
    public string ReaderName { get; set; } = string.Empty;
    public int ReaderId { get; set; }
    public string OperationCode { get; set; } = string.Empty;
    public string OperationLabel { get; set; } = string.Empty;
}

public class DictionaryAuthorDto
{
    public int Id { get; set; }
    public string? LastName { get; set; }
    public string? FirstName { get; set; }
    public string? MiddleName { get; set; }
    public string? Pseudonym { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public bool IsArchived { get; set; }
}

public class DictionaryItemDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsArchived { get; set; }
}

public class DashboardSummaryDto
{
    public int TotalBooks { get; set; }
    public int TotalCopies { get; set; }
    public int AvailableCopies { get; set; }
    public int LoanedCopies { get; set; }
    public int LostCopies { get; set; }
    public int WrittenOffCopies { get; set; }
    public int TotalReaders { get; set; }
    public int ReadersWithBooks { get; set; }
    public int DebtorsCount { get; set; }
    public decimal TotalDebtAmount { get; set; }
    public int OverdueLoansCount { get; set; }
    public List<JournalItemDto> RecentOperations { get; set; } = new();
    public List<TopBookDto> TopBooks { get; set; } = new();
}

public class TopBookDto
{
    public int BookId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Authors { get; set; } = string.Empty;
    public long LoansCount { get; set; }
}

public record IssueBookRequest(int ReaderId, int BookCopyId);
public record IssueEligibilityDto(bool CanIssue, string? BlockReason);
public record ReturnBookRequest(short NewStateScore);
public record CreateAuthorRequest(string? LastName, string? FirstName, string? MiddleName, string? Pseudonym);
public record CreateNamedRequest(string Name);

public class SystemSettingsDto
{
    public int MaxBooksPerReader { get; set; }
    public int ShortLoanDays { get; set; }
    public int LongLoanDays { get; set; }
    public int BanDaysForShortLoan { get; set; }
    public decimal PenaltyBaseAmount { get; set; }
    public decimal PenaltyPercentDisplay { get; set; }
    public int NewBookAgeThreshold { get; set; }
    public int RareBookCopiesThreshold { get; set; }
}

public class DbAdminOverviewDto
{
    public string PostgresVersion { get; set; } = string.Empty;
    public string DatabaseName { get; set; } = string.Empty;
    public string DatabaseSizePretty { get; set; } = string.Empty;
    public int ActiveConnections { get; set; }
    public List<DbTableStatDto> Tables { get; set; } = new();
    public List<DbIndexDto> Indexes { get; set; } = new();
    public List<DbTriggerDto> Triggers { get; set; } = new();
    public List<AuditLogDto> RecentAuditLogs { get; set; } = new();
}

public record DbTableStatDto(string TableName, long RowCount, long DataSizeBytes, long IndexSizeBytes)
{
    public long TotalSizeBytes => DataSizeBytes + IndexSizeBytes;
}

public record DbIndexDto(string TableName, string IndexName, string IndexDef);
public record DbTriggerDto(string TriggerName, string TableName, string EventManipulation, string ActionTiming);
public record AuditLogDto(long Id, string TableName, int? RecordId, string Action, string ActorUsername, string Details, string CreatedAt);
public record SqlQueryRequest(string Sql);

public class SqlQueryResultDto
{
    public List<string> Columns { get; set; } = new();
    public List<Dictionary<string, object?>> Rows { get; set; } = new();
    public double ExecutionTimeMs { get; set; }
    public int RowCount { get; set; }
}
