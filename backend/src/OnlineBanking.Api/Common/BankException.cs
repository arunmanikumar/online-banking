using System.Net;

namespace OnlineBanking.Api.Common;

/// <summary>
/// An expected business-rule failure (insufficient funds, unknown account, ...).
/// The global exception handler turns it into an RFC 7807 "problem details" response with a
/// stable machine-readable <see cref="Code"/> the frontend can switch on.
/// </summary>
public class BankException(HttpStatusCode status, string code, string message) : Exception(message)
{
    public HttpStatusCode Status { get; } = status;
    public string Code { get; } = code;

    public static BankException NotFound(string what) =>
        new(HttpStatusCode.NotFound, "not_found", $"{what} was not found.");

    public static BankException Rule(string code, string message) =>
        new(HttpStatusCode.UnprocessableEntity, code, message);

    public static BankException Conflict(string code, string message) =>
        new(HttpStatusCode.Conflict, code, message);
}
