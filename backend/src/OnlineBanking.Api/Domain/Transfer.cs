namespace OnlineBanking.Api.Domain;

public enum TransferKind
{
    /// <summary>Between two accounts owned by the same customer.</summary>
    OwnAccount,

    /// <summary>To one of the customer's saved payees.</summary>
    Payee,
}

/// <summary>
/// The record of a completed money movement. It ties together the debit entry on the source
/// account and the credit entry on the destination account, and remembers the client's
/// idempotency key so a repeated request returns this same transfer instead of moving money again.
/// </summary>
public class Transfer
{
    public Guid Id { get; set; }

    public Guid CustomerId { get; set; }

    /// <summary>
    /// Client-generated unique key (a UUID). There is a unique index on (CustomerId, IdempotencyKey),
    /// so the database itself guarantees a key can only ever be used once per customer.
    /// </summary>
    public string IdempotencyKey { get; set; } = "";

    /// <summary>
    /// Hash of the request body. If the same key is re-sent with a different body,
    /// that is a client bug and we reject it rather than guess which one was meant.
    /// </summary>
    public string RequestHash { get; set; } = "";

    public TransferKind Kind { get; set; }
    public Guid FromAccountId { get; set; }
    public Guid ToAccountId { get; set; }
    public Guid? PayeeId { get; set; }

    public long AmountMinor { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
