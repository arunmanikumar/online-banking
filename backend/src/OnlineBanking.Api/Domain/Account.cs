namespace OnlineBanking.Api.Domain;

public enum AccountType
{
    Checking,
    Savings,

    /// <summary>
    /// A bank-owned account that stands in for "money leaving the bank" (e.g. paying a utility company).
    /// Having it lets every transfer be a balanced debit + credit pair (double-entry bookkeeping).
    /// </summary>
    Clearing,
}

public class Account
{
    public Guid Id { get; set; }

    /// <summary>Null for bank-owned accounts such as the external clearing account.</summary>
    public Guid? CustomerId { get; set; }
    public Customer? Customer { get; set; }

    public string Name { get; set; } = "";
    public string AccountNumber { get; set; } = "";
    public AccountType Type { get; set; }
    public string Currency { get; set; } = "USD";

    /// <summary>
    /// Balance in minor units (cents). Money is stored as an integer, never as float/double,
    /// so there are no rounding errors (0.1 + 0.2 != 0.3 in binary floating point).
    /// </summary>
    public long BalanceMinor { get; set; }

    /// <summary>
    /// Optimistic concurrency token. EF Core adds "WHERE Version = @original" to every UPDATE, so if two
    /// requests read the same balance and both try to write, the second one fails instead of silently
    /// overwriting the first (the classic "lost update" problem).
    /// </summary>
    public long Version { get; set; }

    public List<LedgerEntry> Entries { get; set; } = new();
}
