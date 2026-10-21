using System.ComponentModel.DataAnnotations;
using OnlineBanking.Api.Common;
using OnlineBanking.Api.Domain;

namespace OnlineBanking.Api.Features.Accounts;

public record AccountResponse(Guid Id, string Name, string MaskedNumber, string Type, string Currency, decimal Balance)
{
    public static AccountResponse From(Account a) =>
        new(a.Id, a.Name, Mask(a.AccountNumber), a.Type.ToString(), a.Currency, Money.ToMajor(a.BalanceMinor));

    /// <summary>Show only the last four digits, like a bank statement does.</summary>
    public static string Mask(string number) => number.Length <= 4 ? number : "••••" + number[^4..];
}

public record TransactionResponse(
    long Id,
    DateTime BookedAt,
    string Description,
    string Category,
    string Type,
    decimal Amount,
    decimal BalanceAfter,
    Guid? TransferId)
{
    public static TransactionResponse From(LedgerEntry e) => new(
        e.Id,
        DateTime.SpecifyKind(e.BookedAtUtc, DateTimeKind.Utc),
        e.Description,
        e.Category,
        e.Direction == EntryDirection.Debit ? "debit" : "credit",
        Money.ToMajor(e.AmountMinor),
        Money.ToMajor(e.BalanceAfterMinor),
        e.TransferId);
}

public record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
}

/// <summary>Query-string filters for the history screen. Validated automatically by [ApiController].</summary>
public class TransactionQuery : IValidatableObject
{
    /// <summary>Inclusive start date (yyyy-MM-dd).</summary>
    public DateOnly? From { get; set; }

    /// <summary>Inclusive end date (yyyy-MM-dd).</summary>
    public DateOnly? To { get; set; }

    /// <summary>"debit" or "credit". Empty means both.</summary>
    [RegularExpression("^(debit|credit)$", ErrorMessage = "Type must be 'debit' or 'credit'.")]
    public string? Type { get; set; }

    /// <summary>Case-insensitive text search over description and category.</summary>
    [StringLength(100)]
    public string? Search { get; set; }

    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 20;

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (From is { } from && To is { } to && from > to)
            yield return new ValidationResult("'From' must be on or before 'To'.", new[] { nameof(From) });
    }
}
