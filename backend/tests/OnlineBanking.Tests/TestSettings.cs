using Microsoft.Extensions.Configuration;

namespace OnlineBanking.Tests;

/// <summary>
/// Test settings loaded from this project's User Secrets (SeedData:DemoPassword).
/// Set once with: dotnet user-secrets set "SeedData:DemoPassword" "&lt;password&gt;"
/// </summary>
public static class TestSettings
{
    private static readonly IConfiguration Configuration = new ConfigurationBuilder()
        .AddUserSecrets(typeof(TestSettings).Assembly)
        .Build();

    public static string DemoPassword =>
        Configuration["SeedData:DemoPassword"]
        ?? throw new InvalidOperationException(
            "SeedData:DemoPassword is not set. Run: dotnet user-secrets set \"SeedData:DemoPassword\" \"<password>\" in the tests project folder.");
}
