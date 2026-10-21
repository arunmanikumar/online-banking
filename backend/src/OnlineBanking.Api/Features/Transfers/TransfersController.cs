using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OnlineBanking.Api.Auth;
using OnlineBanking.Api.Common;
using OnlineBanking.Api.Features.Accounts;

namespace OnlineBanking.Api.Features.Transfers;

[ApiController]
[Authorize]
[Route("api/transfers")]
public class TransfersController(TransferService service) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<TransferResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<TransferResponse> Create(CreateTransferRequest request, CancellationToken ct)
    {
        var customerId = User.GetCustomerId();
        var (transfer, toDescription) = await service.ExecuteAsync(customerId, request, ct);
        return new TransferResponse(
            transfer.Id,
            Money.ToMajor(transfer.AmountMinor),
            transfer.Note ?? "",
            DateTime.SpecifyKind(transfer.CreatedAtUtc, DateTimeKind.Utc),
            "",        // FromAccountName – client fills this from its own state
            toDescription);
    }
}
