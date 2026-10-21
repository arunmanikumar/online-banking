# Feathers Online Banking — Prototype

A working online banking prototype for the Feathers coding assignment.

**Stack:** .NET 10 Web API (backend) · React 18 + TypeScript + Vite (frontend) · SQLite (demo database)

---

## How to run

### Prerequisites

| Tool | Version |
|------|---------|
| .NET SDK | 10.0+ |
| Node.js | 18+ |

### Backend

```bash
cd backend/src/OnlineBanking.Api
dotnet run
# API available at http://localhost:5080
# Swagger UI at http://localhost:5080/swagger
```

The app creates `banking.db` (SQLite) on first run and seeds it with two demo users,
their accounts, 120 days of fictional transaction history, and saved payees.

**Demo credentials**

| Username | Password |
|----------|----------|
| alice |  |
| bob | |

### Frontend

```bash
cd frontend
npm install
npm run dev
# Opens at http://localhost:5173
```

The Vite dev server proxies `/api/*` to the .NET backend, so no CORS setup is needed.

### Tests

```bash
cd backend
dotnet test
```

17 integration tests cover authentication, account access, transaction filtering, and all
transfer rules (idempotency, insufficient funds, cross-customer access, same-account, zero amount).

---

## Key design decisions

### Double-entry bookkeeping

Every money movement produces **two** ledger entries — a debit on the source account and a
credit on the destination — inside a single database transaction. This mirrors how real banks
work and means the database is always in a self-consistent state: the sum of all credits minus
all debits always equals the current balance.

### Running balance stored at write time

`LedgerEntry.BalanceAfterMinor` is written inside the same transaction that updates
`Account.BalanceMinor`. Storing it once means the history screen never needs to recompute it —
it is always accurate because it was captured at the exact moment the entry was booked.

### Integer cents, never float

Money is stored as `long` minor units (cents). Binary floating-point arithmetic cannot
represent many decimal values exactly: `0.1 + 0.2 != 0.3` in IEEE 754. All amounts are
converted to and from `decimal` at the API boundary only, using the `Money` helper class.

### Idempotent transfers

The client generates a UUID on the confirm screen and sends it as `idempotencyKey`. The server
stores a unique index on `(CustomerId, IdempotencyKey)`. A duplicate request hits that index
before any money moves and returns the original result. The `RequestHash` field catches the
edge case of a reused key with a different body, which would be a client bug.

### Server-side session store

The default ASP.NET Core cookie behaviour stores the whole identity in the cookie, so revoking
a session is impossible — a stolen cookie keeps working until it expires. `InMemoryTicketStore`
stores the identity in server memory instead; the cookie carries only a random session id.
Signing out removes the server-side entry immediately.
For production: replace with a Redis-backed store so sessions survive restarts.

### IDOR prevention

`FindOwnedAccount` filters by both `Id` and `CustomerId`. Requesting another customer's account
returns 404 (not 403), which avoids confirming that the account exists.

### Input validation

`[ApiController]` automatically returns 400 for model-validation failures.
Business-rule failures (insufficient funds, same account, etc.) throw a `BankException`
which the `GlobalExceptionHandler` turns into RFC 7807 problem-details JSON with a
machine-readable `code` field the frontend can switch on.

### AI assistant

The assistant bundles the last 60 transactions per account into a JSON context block and
sends it to Claude (or returns a mock if no API key is configured). It is read-only by
construction: the LLM has no tools and cannot call any endpoint.
To enable the real assistant, set `Assistant:Provider` to `Anthropic` and add
`Assistant:AnthropicApiKey` to `appsettings.json` or an environment variable.

### Trade-offs and what was left out

- **Auth**: no refresh tokens, no 2FA, no account lock-out after N failed logins (the rate
  limiter on the login endpoint is a partial mitigation). The ticket store is in-memory and
  does not survive a server restart.
- **Database**: EF Core's `EnsureCreated()` is used instead of migrations
- **Pagination cursor vs. offset**: offset-based paging is used because it is simpler.
  Cursor-based paging is more correct for real-time feeds but requires extra complexity.
- **No account creation UI**: accounts and payees are seeded at startup.

---

## How AI tools were used

- **Scaffolding** — Claude generated the initial domain model, EF Core configuration, and
  controller structure from a prose description of the requirements.
- **Correction of AI output** — the first draft of `TransferService` used `decimal` for all
  monetary storage. This was rejected because `decimal` is not native to SQLite and introduces
  implicit rounding at the ORM boundary. I replaced it with `long` minor units and added the
  `Money` helper class with explicit precision rules. The seed data also initially used `Guid`
  strings with embedded letters that are not valid hexadecimal (e.g. `"a11ce000-...-0s1"`);
  the `0s1` caused a runtime `FormatException` at parse time. These were corrected to fully
  valid GUIDs before the tests were run.
- **Test design** — 
Passwords are hardcoded which are removed from the tests and used usersecret
The idempotency test was initially wrong: it created an unauthenticated client to read balances (which returns 401).
  This was identified from the test output and corrected to read balances from the same
  authenticated client before and after the transfer pair.

