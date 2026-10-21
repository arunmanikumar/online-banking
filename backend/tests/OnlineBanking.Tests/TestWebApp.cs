using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace OnlineBanking.Tests;

/// <summary>
/// Creates an in-memory ASP.NET Core application for integration tests.
///
/// Why we keep a SqliteConnection open:
/// SQLite in-memory databases are destroyed when their last connection closes.
/// We hold one "anchor" connection open for the factory's lifetime so the database
/// (schema + seed data) survives across multiple DbContext scopes within the same test run.
/// </summary>
public class TestWebApp : WebApplicationFactory<Program>, IAsyncDisposable
{
    private readonly SqliteConnection _keepAlive;

    public TestWebApp()
    {
        _keepAlive = new SqliteConnection("Data Source=:memory:;Cache=Shared");
        _keepAlive.Open();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            // Remove the real database registration …
            var descriptor = services.Single(s => s.ServiceType == typeof(DbContextOptions<BankDbContext>));
            services.Remove(descriptor);

            // … and replace it with the already-open in-memory connection.
            // All DbContext instances will share the same in-memory database.
            services.AddDbContext<BankDbContext>(opts =>
                opts.UseSqlite(_keepAlive));
        });

        // Feed the demo password from the test project's User Secrets into the app's configuration.
        builder.ConfigureAppConfiguration(cfg =>
            cfg.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SeedData:DemoPassword"] = TestSettings.DemoPassword,
            }));

        builder.UseEnvironment("Development");
    }

    // Seed after the host is fully built.
    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);

        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BankDbContext>();
        db.Database.EnsureCreated();
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        SeedData.Seed(db, configuration, nowUtc: new DateTime(2024, 10, 1, 12, 0, 0, DateTimeKind.Utc));

        return host;
    }

    public async ValueTask DisposeAsync()
    {
        await _keepAlive.DisposeAsync();
        GC.SuppressFinalize(this);
    }
}
