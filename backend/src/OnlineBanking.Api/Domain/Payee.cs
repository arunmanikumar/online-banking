namespace OnlineBanking.Api.Domain;

/// <summary>
/// A saved recipient. In this prototype every payee points at an account inside the bank:
/// either another customer's account, or the bank's clearing account for outside companies.
/// </summary>
public class Payee
{
    public Guid Id { get; set; }

    public Guid CustomerId { get; set; }
    public Customer? Customer { get; set; }

    public string Name { get; set; } = "";
    public string BankName { get; set; } = "";

    /// <summary>The recipient's account number as shown to the customer (masked in the API).</summary>
    public string AccountNumber { get; set; } = "";

    /// <summary>The internal account that receives the credit side of the transfer.</summary>
    public Guid DestinationAccountId { get; set; }
    public Account? DestinationAccount { get; set; }
}
