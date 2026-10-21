using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OnlineBanking.Api.Auth;
using OnlineBanking.Api.Common;
using OnlineBanking.Api.Data;
using OnlineBanking.Api.Domain;
using OnlineBanking.Api.Features.Assistant;
using OnlineBanking.Api.Features.Transfers;

var builder = WebApplication.CreateBuilder(args);

// ── Persistence ──────────────────────────────────────────────────────────────
builder.Services.AddDbContext<BankDbContext>(opts =>
    opts.UseSqlite(builder.Configuration.GetConnectionString("Bank")));

// ── Authentication: HttpOnly cookie with server-side session store ────────────
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<ITicketStore, InMemoryTicketStore>();
builder.Services.AddOptions<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme);
builder.Services.AddSingleton<IPostConfigureOptions<CookieAuthenticationOptions>, ConfigureTicketStore>();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(opts =>
    {
        opts.Cookie.HttpOnly = true;     // JavaScript cannot read the cookie → XSS cannot steal the session.
        opts.Cookie.SameSite = SameSiteMode.Strict; // CSRF protection for same-site deploys.
        opts.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest; // Allow HTTP in dev.
        opts.SlidingExpiration = true;
        opts.ExpireTimeSpan = TimeSpan.FromHours(8);

        // Return JSON instead of redirecting to a login page (this is an API, not a server-rendered app).
        opts.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = StatusCodes.Status401Unauthorized; return Task.CompletedTask; };
        opts.Events.OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = StatusCodes.Status403Forbidden; return Task.CompletedTask; };
    });
builder.Services.AddAuthorization();

builder.Services.AddScoped<IPasswordHasher<Customer>, PasswordHasher<Customer>>();

// ── CORS: allow the React dev server during development ───────────────────────
builder.Services.AddCors(opts =>
    opts.AddDefaultPolicy(policy =>
        policy
            .WithOrigins("http://localhost:5173")   // Vite default dev port
            .AllowCredentials()                      // Needed for cookies
            .AllowAnyHeader()
            .AllowAnyMethod()));

// ── Rate limiting: brute-force protection on sign-in ─────────────────────────
builder.Services.AddRateLimiter(opts =>
    opts.AddPolicy("login", ctx =>
        RateLimitPartition.GetSlidingWindowLimiter(
            partitionKey: ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new SlidingWindowRateLimiterOptions
            {
                Window = TimeSpan.FromMinutes(15),
                SegmentsPerWindow = 3,
                PermitLimit = 10,
                QueueLimit = 0,
            })));

// ── Application services ──────────────────────────────────────────────────────
builder.Services.AddScoped<TransferService>();
builder.Services.AddSingleton<AssistantService>();

builder.Services.AddHttpClient("anthropic", client =>
{
    var key = builder.Configuration["Assistant:AnthropicApiKey"];
    if (!string.IsNullOrWhiteSpace(key))
    {
        client.DefaultRequestHeaders.Add("x-api-key", key);
        client.DefaultRequestHeaders.Add("anthropic-version", "2023-06-01");
    }
});

// ── Controllers, Swagger, error handling ─────────────────────────────────────
builder.Services.AddControllers()
    .AddJsonOptions(opts =>
        opts.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(opts =>
{
    opts.SwaggerDoc("v1", new() { Title = "Feathers Online Banking API", Version = "v1" });
});

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

var app = builder.Build();

// ── Apply migrations and seed demo data ──────────────────────────────────────
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<BankDbContext>();
    var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
    db.Database.EnsureCreated();  // Creates the schema without EF migrations (suitable for SQLite prototypes)
    SeedData.Seed(db, configuration);
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseExceptionHandler();
app.UseRateLimiter();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

// Expose the type to the test project's WebApplicationFactory without making it internal.
public partial class Program { }
