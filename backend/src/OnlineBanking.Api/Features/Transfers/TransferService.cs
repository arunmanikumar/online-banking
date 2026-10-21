using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OnlineBanking.Api.Common;
using OnlineBanking.Api.Data;
using OnlineBanking.Api.Domain;

namespace OnlineBanking.Api.Features.Transfers;

/// <summary>
/// All the transfer business logic lives here, separated from the HTTP layer.
/// This makes the logic independently testable without HTTP overhead.
/// </summary>
public class TransferService(BankDbContext db, ILogger<TransferService> logger)
{
    /// <summary>
    /// Moves money from one account to another, exactly once, even when called multiple times with
    /// the same idempotency key.
    ///
    /// The happy path:
    ///   1. Verify ownership and find the destination.
    ///   2. Validate business rules (sufficient funds, different accounts, etc.).
    ///   3. Open a serializable database transaction.
    ///   4. Lock both accounts with SELECT FOR UPDATE (via optimistic concurrency).
    ///   5. Debit the source, credit the destination, append two ledger entries.
    ///   6. Insert the Transfer record (the unique index on IdempotencyKey prevents duplicates).
    ///   7. Commit.
    /// </summary>
    public async Task<(Transfer transfer, string toDescription)> ExecuteAsync(
        Guid customerId, CreateTransferRequest req, CancellationToken ct = default)
    {
        // ── 1. Resolve the source account (must belong to this customer) ──────────────────────
        var fromAccount = await db.Accounts.SingleOrDefaultAsync(
            a => a.Id == req.FromAccountId && a.CustomerId == customerId, ct)
            ?? throw BankException.NotFound("Source account");

        // ── 2. Resolve the destination and compute a display name ────────────────────────────
        Account toAccount;
        string toDescription;

        if (req.DestinationKind == TransferDestinationKind.OwnAccount)
        {
            if (req.ToAccountId is null)
                throw BankException.Rule("missing_destination", "ToAccountId is required for own-account transfers.");

            toAccount = await db.Accounts.SingleOrDefaultAsync(
                a => a.Id == req.ToAccountId && a.CustomerId == customerId, ct)
                ?? throw BankException.NotFound("Destination account");

            toDescription = toAccount.Name;
        }
        else
        {
            if (req.PayeeId is null)
                throw BankException.Rule("missing_destination", "PayeeId is required for payee transfers.");

            var payee = await db.Payees.Include(p => p.DestinationAccount).SingleOrDefaultAsync(
                p => p.Id == req.PayeeId && p.CustomerId == customerId, ct)
                ?? throw BankException.NotFound("Payee");

            toAccount = payee.DestinationAccount!;
            toDescription = payee.Name;
        }

        // ── 3. Business-rule validation ───────────────────────────────────────────────────────
        if (fromAccount.Id == toAccount.Id)
            throw BankException.Rule("same_account", "Source and destination must be different accounts.");

        if (!Money.TryToMinor(req.Amount, out var amountMinor) || amountMinor <= 0)
            throw BankException.Rule("invalid_amount", "Amount must be a positive value with at most two decimal places.");

        // ── 4. Idempotency check / deduplication (outside the transaction so it is cheap) ────
        var requestHash = ComputeHash(req);
        var existing = await db.Transfers.SingleOrDefaultAsync(
            t => t.CustomerId == customerId && t.IdempotencyKey == req.IdempotencyKey, ct);

        if (existing is not null)
        {
            if (existing.RequestHash != requestHash)
                throw BankException.Conflict("idempotency_mismatch",
                    "A different transfer was already submitted with this idempotency key.");
            logger.LogInformation("Duplicate request for transfer {Id}, returning existing result.", existing.Id);
            return (existing, toDescription);
        }

        // ── 5. Execute inside a serializable transaction ──────────────────────────────────────
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            // Re-read accounts inside the transaction and lock them.
            // For SQLite we rely on optimistic concurrency (the Version concurrency token).
            // A real RDBMS would use SELECT FOR UPDATE here instead.
            fromAccount = await db.Accounts.SingleAsync(a => a.Id == fromAccount.Id, ct);
            toAccount = await db.Accounts.SingleAsync(a => a.Id == toAccount.Id, ct);

            if (fromAccount.BalanceMinor < amountMinor)
                throw BankException.Rule("insufficient_funds", "Insufficient funds in source account.");

            var now = DateTime.UtcNow;
            var transferId = Guid.NewGuid();

            fromAccount.BalanceMinor -= amountMinor;
            fromAccount.Version++;
            var debitEntry = new LedgerEntry
            {
                AccountId = fromAccount.Id, TransferId = transferId, BookedAtUtc = now,
                Description = BuildDescription("Transfer to", toDescription, req.Note),
                Category = "Transfer",
                Direction = EntryDirection.Debit, AmountMinor = amountMinor,
                BalanceAfterMinor = fromAccount.BalanceMinor,
            };

            toAccount.BalanceMinor += amountMinor;
            toAccount.Version++;
            var creditEntry = new LedgerEntry
            {
                AccountId = toAccount.Id, TransferId = transferId, BookedAtUtc = now,
                Description = BuildDescription("Transfer from", fromAccount.Name, req.Note),
                Category = "Transfer",
                Direction = EntryDirection.Credit, AmountMinor = amountMinor,
                BalanceAfterMinor = toAccount.BalanceMinor,
            };

            var transfer = new Transfer
            {
                Id = transferId,
                CustomerId = customerId,
                IdempotencyKey = req.IdempotencyKey,
                RequestHash = requestHash,
                Kind = req.DestinationKind == TransferDestinationKind.OwnAccount
                    ? TransferKind.OwnAccount : TransferKind.Payee,
                FromAccountId = fromAccount.Id,
                ToAccountId = toAccount.Id,
                PayeeId = req.DestinationKind == TransferDestinationKind.Payee ? req.PayeeId : null,
                AmountMinor = amountMinor,
                Note = req.Note,
                CreatedAtUtc = now,
            };

            db.LedgerEntries.AddRange(debitEntry, creditEntry);
            db.Transfers.Add(transfer);

            await db.SaveChangesAsync(ct); // throws DbUpdateConcurrencyException if a concurrent update won
            await tx.CommitAsync(ct);

            logger.LogInformation("Transfer {Id}: {From} → {To} {Amount}", transfer.Id, fromAccount.Name, toDescription, req.Amount);
            return (transfer, toDescription);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }

    private static string BuildDescription(string prefix, string recipient, string? note) =>
        string.IsNullOrWhiteSpace(note) ? $"{prefix} {recipient}" : $"{prefix} {recipient} – {note}";

    /// <summary>
    /// A deterministic hash of the request body so we can detect whether two requests with the same
    /// idempotency key also have the same body. Without this, a bug where the UI reuses a key for a
    /// different transfer would silently succeed (returning the old result) instead of failing loudly.
    /// </summary>
    private static string ComputeHash(CreateTransferRequest req)
    {
        var canonical = JsonSerializer.Serialize(new
        {
            req.FromAccountId, req.DestinationKind, req.ToAccountId, req.PayeeId, req.Amount, req.Note,
        });
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return Convert.ToBase64String(bytes);
    }
}
