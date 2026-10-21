namespace OnlineBanking.Tests;

/// <summary>Tests for the sign-in / sign-out lifecycle.</summary>
public class AuthTests(TestWebApp app) : IClassFixture<TestWebApp>
{
    [Fact]
    public async Task Login_ReturnsOk_WithValidCredentials()
    {
        var client = app.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new { username = "alice", password = TestSettings.DemoPassword });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<dynamic>();
        Assert.NotNull(body);
    }

    [Fact]
    public async Task Login_Returns401_WithWrongPassword()
    {
        var client = app.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new { username = "alice", password = "wrong!" });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_Returns401_WithUnknownUsername()
    {
        var client = app.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new { username = "nobody", password = "wrong!" });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_Returns401_WhenNotLoggedIn()
    {
        var client = app.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Me_ReturnsUser_AfterLogin()
    {
        var client = app.CreateClient();
        await client.PostAsJsonAsync("/api/auth/login", new { username = "alice", password = TestSettings.DemoPassword });
        var response = await client.GetAsync("/api/auth/me");
        response.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task AccountsApi_Returns401_WhenNotLoggedIn()
    {
        var client = app.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/accounts")).StatusCode);
    }
}
