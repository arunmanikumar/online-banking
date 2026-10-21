using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OnlineBanking.Api.Auth;
using OnlineBanking.Api.Data;
using OnlineBanking.Api.Features.Accounts;

namespace OnlineBanking.Api.Features.Payees;

public record PayeeResponse(Guid Id, string Name, string BankName, string MaskedNumber);

[ApiController]
[Authorize]
[Route("api/payees")]
public class PayeesController(BankDbContext db) : ControllerBase
{
    /// <summary>The signed-in customer's saved payees.</summary>
    [HttpGet]
    public async Task<IReadOnlyList<PayeeResponse>> List()
    {
        var customerId = User.GetCustomerId();
        var payees = await db.Payees.AsNoTracking()
            .Where(p => p.CustomerId == customerId)
            .OrderBy(p => p.Name)
            .ToListAsync();
        return payees.Select(p => new PayeeResponse(p.Id, p.Name, p.BankName, AccountResponse.Mask(p.AccountNumber))).ToList();
    }
}
