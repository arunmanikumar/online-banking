using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using OnlineBanking.Api.Domain;

namespace OnlineBanking.Api.Data;

/// <summary>
/// Fictional demo data. History is generated from a fixed random seed so every run looks the same,
/// and each entry's running balance is computed as it is generated so the numbers always add up.
/// </summary>
public static class SeedData
{
    // Fixed ids make the data easy to reference in tests.
    public static readonly Guid AliceId = Guid.Parse("a11ce000-0000-0000-0000-000000000001");
    public static readonly Guid BobId = Guid.Parse("b0b00000-0000-0000-0000-000000000002");
    public static readonly Guid AliceChecking = Guid.Parse("a11ce000-0000-0000-0000-000000000011");
    public static readonly Guid AliceSavings = Guid.Parse("a11ce000-0000-0000-0000-000000000012");
    public static readonly Guid BobChecking = Guid.Parse("b0b00000-0000-0000-0000-000000000021");
    public static readonly Guid BobSavings = Guid.Parse("b0b00000-0000-0000-0000-000000000022");
    public static readonly Guid ClearingAccount = Guid.Parse("c1ea0000-0000-0000-0000-000000000001");

    public static void Seed(BankDbContext db, IConfiguration configuration, DateTime? nowUtc = null)
    {
        if (db.Customers.Any()) return;

        var now = nowUtc ?? DateTime.UtcNow;
        var demoPassword = configuration["SeedData:DemoPassword"] ?? throw new InvalidOperationException("SeedData:DemoPassword is not configured.");
        var hasher = new PasswordHasher<Customer>();

        var alice = new Customer { Id = AliceId, Username = "alice", FullName = "Alice Johnson" };
        var bob = new Customer { Id = BobId, Username = "bob", FullName = "Bob Martinez" };
        alice.PasswordHash = hasher.HashPassword(alice, demoPassword);
        bob.PasswordHash = hasher.HashPassword(bob, demoPassword);

        var clearing = new Account
        {
            Id = ClearingAccount, Name = "External payments clearing", AccountNumber = "9999000000",
            Type = AccountType.Clearing,
        };

        var aliceChecking = NewAccount(AliceChecking, alice.Id, "Everyday Checking", "1002003001", AccountType.Checking);
        var aliceSavings = NewAccount(AliceSavings, alice.Id, "Rainy Day Savings", "1002003002", AccountType.Savings);
        var bobChecking = NewAccount(BobChecking, bob.Id, "Checking", "1002004001", AccountType.Checking);
        var bobSavings = NewAccount(BobSavings, bob.Id, "Savings", "1002004002", AccountType.Savings);

        db.Customers.AddRange(alice, bob);
        db.Accounts.AddRange(clearing, aliceChecking, aliceSavings, bobChecking, bobSavings);

        var entries = new List<LedgerEntry>();
        entries.AddRange(GenerateCheckingHistory(aliceChecking, now, seed: 42, salaryMinor: 4_200_00, rentMinor: 1_450_00));
        entries.AddRange(GenerateSavingsHistory(aliceSavings, now, openingMinor: 8_500_00));
        entries.AddRange(GenerateCheckingHistory(bobChecking, now, seed: 7, salaryMinor: 3_600_00, rentMinor: 1_200_00));
        entries.AddRange(GenerateSavingsHistory(bobSavings, now, openingMinor: 2_300_00));
        db.LedgerEntries.AddRange(entries);

        db.Payees.AddRange(
            new Payee
            {
                Id = Guid.NewGuid(), CustomerId = alice.Id, Name = "Bob Martinez", BankName = "Feathers Bank",
                AccountNumber = bobChecking.AccountNumber, DestinationAccountId = bobChecking.Id,
            },
            new Payee
            {
                Id = Guid.NewGuid(), CustomerId = alice.Id, Name = "City Power & Light", BankName = "First Utility Bank",
                AccountNumber = "5550001234", DestinationAccountId = clearing.Id,
            },
            new Payee
            {
                Id = Guid.NewGuid(), CustomerId = alice.Id, Name = "Greenfield Apartments", BankName = "Harbor Trust",
                AccountNumber = "7770004321", DestinationAccountId = clearing.Id,
            },
            new Payee
            {
                Id = Guid.NewGuid(), CustomerId = bob.Id, Name = "Alice Johnson", BankName = "Feathers Bank",
                AccountNumber = aliceChecking.AccountNumber, DestinationAccountId = aliceChecking.Id,
            },
            new Payee
            {
                Id = Guid.NewGuid(), CustomerId = bob.Id, Name = "Metro Water", BankName = "First Utility Bank",
                AccountNumber = "5550009876", DestinationAccountId = clearing.Id,
            });

        db.SaveChanges();
    }

    private static Account NewAccount(Guid id, Guid customerId, string name, string number, AccountType type) =>
        new() { Id = id, CustomerId = customerId, Name = name, AccountNumber = number, Type = type };

    private static readonly (string Description, string Category, int MinCents, int MaxCents)[] Spending =
    {
        ("FreshMart Groceries", "Groceries", 25_00, 140_00),
        ("Corner Grocer", "Groceries", 8_00, 45_00),
        ("Bean There Coffee", "Dining", 4_00, 12_00),
        ("Luigi's Trattoria", "Dining", 30_00, 95_00),
        ("QuickFuel Gas Station", "Transport", 35_00, 70_00),
        ("Metro Transit Pass", "Transport", 20_00, 20_00),
        ("StreamBox Subscription", "Entertainment", 15_99, 15_99),
        ("Cineplex Tickets", "Entertainment", 18_00, 40_00),
        ("Online Bookshop", "Shopping", 12_00, 60_00),
        ("PharmaPlus", "Health", 9_00, 55_00),
    };

    /// <summary>About 120 days of salary, rent and everyday card spending.</summary>
    private static IEnumerable<LedgerEntry> GenerateCheckingHistory(
        Account account, DateTime now, int seed, long salaryMinor, long rentMinor)
    {
        var random = new Random(seed);
        var start = now.Date.AddDays(-120);
        var entries = new List<LedgerEntry>();
        long balance = 0;

        void Add(DateTime at, string description, string category, EntryDirection direction, long amount)
        {
            balance += direction == EntryDirection.Credit ? amount : -amount;
            entries.Add(new LedgerEntry
            {
                AccountId = account.Id, BookedAtUtc = at, Description = description, Category = category,
                Direction = direction, AmountMinor = amount, BalanceAfterMinor = balance,
            });
        }

        Add(start.AddHours(9), "Opening balance", "Transfer", EntryDirection.Credit, 2_500_00);

        for (var day = start.AddDays(1); day < now.Date; day = day.AddDays(1))
        {
            if (day.Day == 1) Add(day.AddHours(8), "Acme Corp Payroll", "Income", EntryDirection.Credit, salaryMinor);
            if (day.Day == 3) Add(day.AddHours(10), "Rent - Greenfield Apartments", "Housing", EntryDirection.Debit, rentMinor);
            if (day.Day == 15) Add(day.AddHours(11), "City Power & Light", "Utilities", EntryDirection.Debit, random.Next(60_00, 120_00));

            // 0 to 2 card purchases per day.
            var purchases = random.Next(0, 3);
            for (var i = 0; i < purchases; i++)
            {
                var (description, category, min, max) = Spending[random.Next(Spending.Length)];
                var amount = min == max ? min : random.Next(min, max);
                Add(day.AddHours(12 + i * 3).AddMinutes(random.Next(0, 59)), description, category, EntryDirection.Debit, amount);
            }
        }

        account.BalanceMinor = balance;
        return entries;
    }

    private static IEnumerable<LedgerEntry> GenerateSavingsHistory(Account account, DateTime now, long openingMinor)
    {
        var start = now.Date.AddDays(-120);
        long balance = openingMinor;
        var entries = new List<LedgerEntry>
        {
            new()
            {
                AccountId = account.Id, BookedAtUtc = start.AddHours(9), Description = "Opening balance",
                Category = "Transfer", Direction = EntryDirection.Credit, AmountMinor = openingMinor, BalanceAfterMinor = balance,
            },
        };

        // Monthly interest on the last day of each month.
        for (var day = start.AddDays(1); day < now.Date; day = day.AddDays(1))
        {
            if (day.AddDays(1).Day != 1) continue;
            var interest = balance * 25 / 10_000; // 0.25% per month, integer math in cents
            balance += interest;
            entries.Add(new LedgerEntry
            {
                AccountId = account.Id, BookedAtUtc = day.AddHours(23), Description = "Monthly interest",
                Category = "Interest", Direction = EntryDirection.Credit, AmountMinor = interest, BalanceAfterMinor = balance,
            });
        }

        account.BalanceMinor = balance;
        return entries;
    }
}
