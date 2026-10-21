namespace OnlineBanking.Api.Domain;

public enum EntryDirection
{
    /// <summary>Money out of the account.</summary>
    Debit,

    /// <summary>Money into the account.</summary>
    Credit,
}

/// <summary>
/// One line in an account's transaction history. Entries are append-only: we never update or delete them.
/// A balance correction would be a new, compensating entry. This is what makes the history auditable.
/// </summary>
public class LedgerEntry
{
    public long Id { get; set; }

    public Guid AccountId { get; set; }
    public Account? Account { get; set; }

    /// <summary>Set when the entry was created by a transfer; both sides of a transfer share it.</summary>
    public Guid? TransferId { get; set; }

    /// <summary>UTC timestamp when the entry was booked.</summary>
    public DateTime BookedAtUtc { get; set; }

    public string Description { get; set; } = "";

    /// <summary>Spending category, e.g. "Groceries". Used by filters and the assistant.</summary>
    public string Category { get; set; } = "";

    public EntryDirection Direction { get; set; }

    /// <summary>Always positive. The direction says whether it was added or removed.</summary>
    public long AmountMinor { get; set; }

    /// <summary>
    /// The account balance right after this entry. Stored at write time, inside the same database
    /// transaction as the balance update, so the running balance never has to be recomputed.
    /// </summary>
    public long BalanceAfterMinor { get; set; }
}
