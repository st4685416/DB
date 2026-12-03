using LibSysWeb.Models;
using Microsoft.EntityFrameworkCore;

namespace LibSysWeb.Data;

public class LibraryDbContext : DbContext
{
    public LibraryDbContext(DbContextOptions<LibraryDbContext> options) : base(options)
    {
    }

    public DbSet<StaffUser> StaffUsers => Set<StaffUser>();
    public DbSet<Publisher> Publishers => Set<Publisher>();
    public DbSet<Author> Authors => Set<Author>();
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<Book> Books => Set<Book>();
    public DbSet<BookCopy> BookCopies => Set<BookCopy>();
    public DbSet<Reader> Readers => Set<Reader>();
    public DbSet<Loan> Loans => Set<Loan>();
    public DbSet<SystemSettings> SystemSettings => Set<SystemSettings>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<StaffUser>(e =>
        {
            e.ToTable("staff_users");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.Username).HasColumnName("username").HasMaxLength(50).IsRequired();
            e.Property(x => x.PasswordHash).HasColumnName("password_hash").HasMaxLength(255).IsRequired();
            e.Property(x => x.FullName).HasColumnName("full_name").HasMaxLength(150).IsRequired();
            e.Property(x => x.Role).HasColumnName("role").HasColumnType("staff_role");
            e.Property(x => x.IsActive).HasColumnName("is_active");
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.Property(x => x.LastLoginAt).HasColumnName("last_login_at");
            e.HasIndex(x => x.Username).IsUnique();
        });

        modelBuilder.Entity<Publisher>(e =>
        {
            e.ToTable("publishers");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.Name).HasColumnName("name").HasMaxLength(150).IsRequired();
            e.Property(x => x.IsArchived).HasColumnName("is_archived");
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.HasIndex(x => x.Name).IsUnique();
        });

        modelBuilder.Entity<Author>(e =>
        {
            e.ToTable("authors");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.LastName).HasColumnName("last_name").HasMaxLength(80);
            e.Property(x => x.FirstName).HasColumnName("first_name").HasMaxLength(80);
            e.Property(x => x.MiddleName).HasColumnName("middle_name").HasMaxLength(80);
            e.Property(x => x.Pseudonym).HasColumnName("pseudonym").HasMaxLength(100);
            e.Property(x => x.IsArchived).HasColumnName("is_archived");
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
        });

        modelBuilder.Entity<Tag>(e =>
        {
            e.ToTable("tags");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.Name).HasColumnName("name").HasMaxLength(80).IsRequired();
            e.Property(x => x.IsArchived).HasColumnName("is_archived");
            e.HasIndex(x => x.Name).IsUnique();
        });

        modelBuilder.Entity<Book>(e =>
        {
            e.ToTable("books");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.Title).HasColumnName("title").HasMaxLength(250).IsRequired();
            e.Property(x => x.PublicationYear).HasColumnName("publication_year");
            e.Property(x => x.Price).HasColumnName("price").HasPrecision(10, 2);
            e.Property(x => x.PublisherId).HasColumnName("publisher_id");
            e.Property(x => x.CoverImage).HasColumnName("cover_image");
            e.Property(x => x.CoverMime).HasColumnName("cover_mime").HasMaxLength(50);
            e.Property(x => x.IsArchived).HasColumnName("is_archived");
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at");

            e.HasOne(x => x.Publisher)
                .WithMany(p => p.Books)
                .HasForeignKey(x => x.PublisherId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasMany(b => b.Authors)
                .WithMany(a => a.Books)
                .UsingEntity<Dictionary<string, object>>(
                    "book_authors",
                    j => j.HasOne<Author>().WithMany().HasForeignKey("author_id").OnDelete(DeleteBehavior.Restrict),
                    j => j.HasOne<Book>().WithMany().HasForeignKey("book_id").OnDelete(DeleteBehavior.Cascade),
                    j =>
                    {
                        j.HasKey("book_id", "author_id");
                        j.ToTable("book_authors");
                    });

            e.HasMany(b => b.Tags)
                .WithMany(t => t.Books)
                .UsingEntity<Dictionary<string, object>>(
                    "book_tags",
                    j => j.HasOne<Tag>().WithMany().HasForeignKey("tag_id").OnDelete(DeleteBehavior.Cascade),
                    j => j.HasOne<Book>().WithMany().HasForeignKey("book_id").OnDelete(DeleteBehavior.Cascade),
                    j =>
                    {
                        j.HasKey("book_id", "tag_id");
                        j.ToTable("book_tags");
                    });
        });

        modelBuilder.Entity<BookCopy>(e =>
        {
            e.ToTable("book_copies");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.BookId).HasColumnName("book_id");
            e.Property(x => x.ArrivalDate).HasColumnName("arrival_date");
            e.Property(x => x.StateScore).HasColumnName("state_score");
            e.Property(x => x.Status).HasColumnName("status").HasColumnType("book_copy_status");
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at");

            e.HasOne(x => x.Book)
                .WithMany(b => b.BookCopies)
                .HasForeignKey(x => x.BookId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Reader>(e =>
        {
            e.ToTable("readers");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.LastName).HasColumnName("last_name").HasMaxLength(80).IsRequired();
            e.Property(x => x.FirstName).HasColumnName("first_name").HasMaxLength(80).IsRequired();
            e.Property(x => x.MiddleName).HasColumnName("middle_name").HasMaxLength(80);
            e.Property(x => x.PassportNumber).HasColumnName("passport_number").HasMaxLength(20).IsRequired();
            e.Property(x => x.Phone).HasColumnName("phone").HasMaxLength(20).IsRequired();
            e.Property(x => x.Email).HasColumnName("email").HasMaxLength(150);
            e.Property(x => x.BirthDate).HasColumnName("birth_date");
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
            e.HasIndex(x => x.PassportNumber).IsUnique();
        });

        modelBuilder.Entity<Loan>(e =>
        {
            e.ToTable("loans");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.ReaderId).HasColumnName("reader_id");
            e.Property(x => x.BookCopyId).HasColumnName("book_copy_id");
            e.Property(x => x.StaffUserId).HasColumnName("staff_user_id");
            e.Property(x => x.IssueDate).HasColumnName("issue_date");
            e.Property(x => x.ExpectedReturnDate).HasColumnName("expected_return_date");
            e.Property(x => x.ActualReturnDate).HasColumnName("actual_return_date");
            e.Property(x => x.IsLost).HasColumnName("is_lost");
            e.Property(x => x.PaymentDate).HasColumnName("payment_date");
            e.Property(x => x.IsLossPaid).HasColumnName("is_loss_paid");
            e.Property(x => x.FixedPrice).HasColumnName("fixed_price").HasPrecision(10, 2);
            e.Property(x => x.FixedPenaltyBaseAmount).HasColumnName("fixed_penalty_base").HasPrecision(10, 2);
            e.Property(x => x.FixedPenaltyPercent).HasColumnName("fixed_penalty_percent").HasPrecision(5, 4);

            e.HasOne(x => x.Reader)
                .WithMany(r => r.Loans)
                .HasForeignKey(x => x.ReaderId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.BookCopy)
                .WithMany(bc => bc.Loans)
                .HasForeignKey(x => x.BookCopyId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.StaffUser)
                .WithMany()
                .HasForeignKey(x => x.StaffUserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<SystemSettings>(e =>
        {
            e.ToTable("system_settings");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.MaxBooksPerReader).HasColumnName("max_books_per_reader");
            e.Property(x => x.ShortLoanDays).HasColumnName("short_loan_days");
            e.Property(x => x.LongLoanDays).HasColumnName("long_loan_days");
            e.Property(x => x.BanDaysForShortLoan).HasColumnName("ban_days_for_short_loan");
            e.Property(x => x.PenaltyBaseAmount).HasColumnName("penalty_base_amount").HasPrecision(10, 2);
            e.Property(x => x.PenaltyPercent).HasColumnName("penalty_percent").HasPrecision(5, 4);
            e.Property(x => x.NewBookAgeThreshold).HasColumnName("new_book_age_threshold");
            e.Property(x => x.RareBookCopiesThreshold).HasColumnName("rare_book_copies_threshold");
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        });

        modelBuilder.Entity<AuditLog>(e =>
        {
            e.ToTable("audit_logs");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.TableName).HasColumnName("table_name").HasMaxLength(64);
            e.Property(x => x.RecordId).HasColumnName("record_id");
            e.Property(x => x.Action).HasColumnName("action").HasColumnType("audit_action_type");
            e.Property(x => x.ActorUsername).HasColumnName("actor_username").HasMaxLength(50);
            e.Property(x => x.Details).HasColumnName("details");
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
        });
    }
}
