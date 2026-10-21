using Microsoft.EntityFrameworkCore;
using OnlineBanking.Api.Domain;

namespace OnlineBanking.Api.Data;

public class BankDbContext(DbContextOptions<BankDbContext> options) : DbContext(options)
{
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<LedgerEntry> LedgerEntries => Set<LedgerEntry>();
    public DbSet<Payee> Payees => Set<Payee>();
    public DbSet<Transfer> Transfers => Set<Transfer>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Customer>(e =>
        {
            e.HasIndex(c => c.Username).IsUnique();
            e.Property(c => c.Username).HasMaxLength(50);
            e.Property(c => c.FullName).HasMaxLength(100);
        });

        model.Entity<Account>(e =>
        {
            e.HasIndex(a => a.AccountNumber).IsUnique();
            e.Property(a => a.Type).HasConversion<string>().HasMaxLength(20);
            e.Property(a => a.Currency).HasMaxLength(3);
            e.Property(a => a.Version).IsConcurrencyToken();
            e.HasOne(a => a.Customer).WithMany(c => c.Accounts).HasForeignKey(a => a.CustomerId);
        });

        model.Entity<LedgerEntry>(e =>
        {
            e.Property(x => x.Direction).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.Description).HasMaxLength(200);
            e.Property(x => x.Category).HasMaxLength(50);
            // The history screen always asks "entries for account X, newest first", so index exactly that.
            e.HasIndex(x => new { x.AccountId, x.BookedAtUtc, x.Id });
            e.HasOne(x => x.Account).WithMany(a => a.Entries).HasForeignKey(x => x.AccountId);
        });

        model.Entity<Payee>(e =>
        {
            e.HasOne(p => p.Customer).WithMany(c => c.Payees).HasForeignKey(p => p.CustomerId);
            e.HasOne(p => p.DestinationAccount).WithMany().HasForeignKey(p => p.DestinationAccountId);
        });

        model.Entity<Transfer>(e =>
        {
            // This unique index is the real double-submit guarantee: even if two identical requests
            // race past every application-level check, only one INSERT can succeed.
            e.HasIndex(t => new { t.CustomerId, t.IdempotencyKey }).IsUnique();
            e.Property(t => t.IdempotencyKey).HasMaxLength(100);
            e.Property(t => t.Kind).HasConversion<string>().HasMaxLength(20);
            e.Property(t => t.Note).HasMaxLength(140);
        });
    }
}
