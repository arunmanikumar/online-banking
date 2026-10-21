using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OnlineBanking.Api.Auth;
using OnlineBanking.Api.Common;
using OnlineBanking.Api.Data;
using OnlineBanking.Api.Domain;

namespace OnlineBanking.Api.Features.Accounts;

[ApiController]
[Authorize]
[Route("api/accounts")]
public class AccountsController(BankDbContext db) : ControllerBase
{
    /// <summary>All accounts owned by the signed-in customer.</summary>
    [HttpGet]
    public async Task<IReadOnlyList<AccountResponse>> List()
    {
        var customerId = User.GetCustomerId();
        var accounts = await db.Accounts.AsNoTracking()
            .Where(a => a.CustomerId == customerId)
            .OrderBy(a => a.Type).ThenBy(a => a.Name)
            .ToListAsync();
        return accounts.Select(AccountResponse.From).ToList();
    }

    [HttpGet("{id:guid}")]
    public async Task<AccountResponse> Get(Guid id) => AccountResponse.From(await FindOwnedAccount(id));

    /// <summary>Transaction history, newest first, with filters and paging.</summary>
    [HttpGet("{id:guid}/transactions")]
    public async Task<PagedResponse<TransactionResponse>> Transactions(Guid id, [FromQuery] TransactionQuery query)
    {
        await FindOwnedAccount(id);

        var entries = db.LedgerEntries.AsNoTracking().Where(e => e.AccountId == id);

        if (query.From is { } from)
            entries = entries.Where(e => e.BookedAtUtc >= from.ToDateTime(TimeOnly.MinValue));
        if (query.To is { } to)
            entries = entries.Where(e => e.BookedAtUtc < to.AddDays(1).ToDateTime(TimeOnly.MinValue)); // inclusive end day
        if (query.Type is "debit")
            entries = entries.Where(e => e.Direction == EntryDirection.Debit);
        if (query.Type is "credit")
            entries = entries.Where(e => e.Direction == EntryDirection.Credit);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            // EF parameterises this value, so it is safe from SQL injection. We still escape the LIKE
            // wildcards so a search for "100%" means the literal text, not "100 followed by anything".
            var pattern = "%" + EscapeLike(query.Search.Trim()) + "%";
            entries = entries.Where(e =>
                EF.Functions.Like(e.Description, pattern, "\\") || EF.Functions.Like(e.Category, pattern, "\\"));
        }

        var total = await entries.CountAsync();
        var page = await entries
            .OrderByDescending(e => e.BookedAtUtc).ThenByDescending(e => e.Id) // Id breaks ties deterministically
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync();

        return new PagedResponse<TransactionResponse>(
            page.Select(TransactionResponse.From).ToList(), query.Page, query.PageSize, total);
    }

    /// <summary>
    /// Loads an account only if it belongs to the signed-in customer. Someone else's account returns
    /// 404, not 403, so the API does not even confirm that the account exists (prevents IDOR probing).
    /// </summary>
    private async Task<Account> FindOwnedAccount(Guid id)
    {
        var customerId = User.GetCustomerId();
        return await db.Accounts.AsNoTracking().SingleOrDefaultAsync(a => a.Id == id && a.CustomerId == customerId)
            ?? throw BankException.NotFound("Account");
    }

    private static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
