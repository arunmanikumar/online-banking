using System.Security.Claims;

namespace OnlineBanking.Api.Auth;

public static class ClaimsPrincipalExtensions
{
    /// <summary>
    /// The signed-in customer's id. Every data query filters by this value, which is what enforces
    /// "customers see only their own information". It comes from the server-side session, never from
    /// a request parameter the client could tamper with.
    /// </summary>
    public static Guid GetCustomerId(this ClaimsPrincipal user)
    {
        var value = user.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new InvalidOperationException("No customer id on an authenticated request.");
        return Guid.Parse(value);
    }
}
