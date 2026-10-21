namespace OnlineBanking.Tests;

public class TransferTests(TestWebApp app) : IClassFixture<TestWebApp>
{
    private async Task<HttpClient> LoggedInClientAsync(string username = "alice")
    {
        var client = app.CreateClient();
        await client.PostAsJsonAsync("/api/auth/login", new { username, password = TestSettings.DemoPassword });
        return client;
    }

    private static object MakeRequest(Guid from, Guid to, decimal amount, string? key = null) => new
    {
        fromAccountId = from,
        destinationKind = 0, // OwnAccount
        toAccountId = to,
        amount,
        idempotencyKey = key ?? Guid.NewGuid().ToString(),
    };

    [Fact]
    public async Task Transfer_SucceedsAndUpdatesBalance()
    {
        var client = await LoggedInClientAsync();
        var beforeAccounts = (await client.GetFromJsonAsync<List<AccountResponse>>("/api/accounts"))!;
        var checking = beforeAccounts.Single(a => a.Id == SeedData.AliceChecking);
        var savings = beforeAccounts.Single(a => a.Id == SeedData.AliceSavings);

        var response = await client.PostAsJsonAsync("/api/transfers",
            MakeRequest(SeedData.AliceChecking, SeedData.AliceSavings, 100m));
        response.EnsureSuccessStatusCode();

        var afterAccounts = (await client.GetFromJsonAsync<List<AccountResponse>>("/api/accounts"))!;
        var afterChecking = afterAccounts.Single(a => a.Id == SeedData.AliceChecking);
        var afterSavings = afterAccounts.Single(a => a.Id == SeedData.AliceSavings);

        Assert.Equal(checking.Balance - 100m, afterChecking.Balance);
        Assert.Equal(savings.Balance + 100m, afterSavings.Balance);
    }

    [Fact]
    public async Task Transfer_InsufficientFunds_Returns422()
    {
        var client = await LoggedInClientAsync();
        // Seed gives Alice ~2 500 opening + ~4 months of salary minus expenses ≈ well under 500 000.
        // 500 000 is within the API's Range limit (1 000 000) but far above any realistic seeded balance.
        var response = await client.PostAsJsonAsync("/api/transfers",
            MakeRequest(SeedData.AliceChecking, SeedData.AliceSavings, 500_000m));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task Transfer_SameAccount_Returns422()
    {
        var client = await LoggedInClientAsync();
        var response = await client.PostAsJsonAsync("/api/transfers",
            MakeRequest(SeedData.AliceChecking, SeedData.AliceChecking, 10m));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task Transfer_IsIdempotent_DoesNotMoveTwice()
    {
        var client = await LoggedInClientAsync();
        var key = Guid.NewGuid().ToString();
        var req = MakeRequest(SeedData.AliceChecking, SeedData.AliceSavings, 50m, key);

        // Read the balance before the transfer so we can assert that it changed exactly once.
        var before = (await client.GetFromJsonAsync<List<AccountResponse>>("/api/accounts"))!;
        var beforeChecking = before.Single(a => a.Id == SeedData.AliceChecking).Balance;

        var r1 = await client.PostAsJsonAsync("/api/transfers", req);
        var r2 = await client.PostAsJsonAsync("/api/transfers", req); // exact same key + body
        r1.EnsureSuccessStatusCode();
        r2.EnsureSuccessStatusCode(); // idempotent: still 200, not 409

        var after = (await client.GetFromJsonAsync<List<AccountResponse>>("/api/accounts"))!;
        var afterChecking = after.Single(a => a.Id == SeedData.AliceChecking).Balance;

        // Money moved exactly once: balance decreased by exactly 50.
        Assert.Equal(beforeChecking - 50m, afterChecking);
    }

    [Fact]
    public async Task Transfer_ZeroAmount_Returns400()
    {
        var client = await LoggedInClientAsync();
        var response = await client.PostAsJsonAsync("/api/transfers",
            MakeRequest(SeedData.AliceChecking, SeedData.AliceSavings, 0m));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Transfer_CannotAccessAnotherCustomersAccount()
    {
        var client = await LoggedInClientAsync("alice");
        // Alice tries to transfer from Bob's checking account
        var response = await client.PostAsJsonAsync("/api/transfers",
            MakeRequest(SeedData.BobChecking, SeedData.AliceChecking, 10m));
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
