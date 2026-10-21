using System.ComponentModel.DataAnnotations;

namespace OnlineBanking.Api.Features.Transfers;

public enum TransferDestinationKind { OwnAccount, Payee }

/// <summary>
/// The client sends the transfer request body. It also generates and sends an IdempotencyKey:
/// a UUID created once when the user confirms, stored in the session or state, and re-sent on any retry.
/// The server uses it to detect and deduplicate double-submits.
/// </summary>
public record CreateTransferRequest
{
    [Required]
    public Guid FromAccountId { get; init; }

    [Required]
    public TransferDestinationKind DestinationKind { get; init; }

    /// <summary>Set when DestinationKind is OwnAccount.</summary>
    public Guid? ToAccountId { get; init; }

    /// <summary>Set when DestinationKind is Payee.</summary>
    public Guid? PayeeId { get; init; }

    [Required, Range(0.01, 1_000_000)]
    public decimal Amount { get; init; }

    [StringLength(140)]
    public string? Note { get; init; }

    /// <summary>Client-generated UUID. Required so the server can deduplicate.</summary>
    [Required, StringLength(100)]
    public string IdempotencyKey { get; init; } = "";
}

public record TransferResponse(
    Guid Id,
    decimal Amount,
    string Note,
    DateTime CreatedAt,
    string FromAccountName,
    string ToDescription);
