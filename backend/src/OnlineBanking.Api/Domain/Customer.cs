namespace OnlineBanking.Api.Domain;

/// <summary>A retail customer who can sign in to online banking.</summary>
public class Customer
{
    public Guid Id { get; set; }

    /// <summary>Login name. Stored lower-case so sign-in is case-insensitive.</summary>
    public string Username { get; set; } = "";

    /// <summary>
    /// Salted, iterated hash (PBKDF2 via ASP.NET Core Identity's PasswordHasher).
    /// We never store or log the plain-text password.
    /// </summary>
    public string PasswordHash { get; set; } = "";

    public string FullName { get; set; } = "";

    public List<Account> Accounts { get; set; } = new();
    public List<Payee> Payees { get; set; } = new();
}
