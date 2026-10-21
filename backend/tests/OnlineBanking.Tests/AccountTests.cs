namespace OnlineBanking.Tests;

public class AccountTests(TestWebApp app) : IClassFixture<TestWebApp>
{
    private async Task<HttpClient> LoggedInClientAsync()
    {
        var client = app.CreateClient();
        await client.PostAsJsonAsync("/api/auth/login", new { username = "alice", password = TestSettings.DemoPassword });
        return client;
    }

    [Fact]
    public async Task List_ReturnsOnlyOwnAccounts()
    {
        var client = await LoggedInClientAsync();
        var accounts = await client.GetFromJsonAsync<List<AccountResponse>>("/api/accounts");
        Assert.NotNull(accounts);
        Assert.True(accounts.Count >= 2, "Alice should have at least 2 accounts.");
        Assert.All(accounts, a => Assert.NotEqual(Guid.Empty, a.Id));
    }

    [Fact]
    public async Task Get_Returns404_ForAnotherCustomersAccount()
    {
        var client = await LoggedInClientAsync(); // Signed in as Alice

        // Bob's checking account id.
        var bobCheckingId = SeedData.BobChecking;
        var response = await client.GetAsync($"/api/accounts/{bobCheckingId}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Transactions_ReturnsPaged_NewestFirst()
    {
        var client = await LoggedInClientAsync();
        var accountId = SeedData.AliceChecking;
        var response = await client.GetFromJsonAsync<PagedResponse<TransactionResponse>>(
            $"/api/accounts/{accountId}/transactions?pageSize=5&page=1");
        Assert.NotNull(response);
        Assert.True(response.Items.Count <= 5);
        Assert.True(response.TotalCount > 10, "Alice should have more than 10 transactions.");
        // Newest first: each entry should be on or after the next.
        for (var i = 0; i < response.Items.Count - 1; i++)
            Assert.True(response.Items[i].BookedAt >= response.Items[i + 1].BookedAt);
    }

    [Fact]
    public async Task Transactions_FilterByType_ReturnsOnlyThatType()
    {
        var client = await LoggedInClientAsync();
        var id = SeedData.AliceChecking;
        var debits = await client.GetFromJsonAsync<PagedResponse<TransactionResponse>>(
            $"/api/accounts/{id}/transactions?type=debit&pageSize=50");
        Assert.NotNull(debits);
        Assert.All(debits.Items, t => Assert.Equal("debit", t.Type));
    }

    [Fact]
    public async Task Transactions_InvalidDateRange_Returns400()
    {
        var client = await LoggedInClientAsync();
        var response = await client.GetAsync(
            $"/api/accounts/{SeedData.AliceChecking}/transactions?from=2024-12-01&to=2024-01-01");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
