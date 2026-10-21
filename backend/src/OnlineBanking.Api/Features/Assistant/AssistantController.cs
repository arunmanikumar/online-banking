using System.ComponentModel.DataAnnotations;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OnlineBanking.Api.Auth;
using OnlineBanking.Api.Common;
using OnlineBanking.Api.Data;

namespace OnlineBanking.Api.Features.Assistant;

public record ChatRequest([Required][StringLength(500)] string Message);
public record ChatResponse(string Reply, bool Mocked);

[ApiController]
[Authorize]
[Route("api/assistant")]
public class AssistantController(BankDbContext db, AssistantService assistant) : ControllerBase
{
    [HttpPost("chat")]
    [ProducesResponseType<ChatResponse>(StatusCodes.Status200OK)]
    public async Task<ChatResponse> Chat(ChatRequest request, CancellationToken ct)
    {
        var customerId = User.GetCustomerId();
        var context = await BuildContext(customerId, ct);
        var reply = await assistant.AskAsync(context, request.Message, ct);
        return reply;
    }

    /// <summary>
    /// Collects data the customer is allowed to see and bundles it as a JSON block.
    /// The LLM can only read what we put here; it has no database access.
    /// </summary>
    private async Task<string> BuildContext(Guid customerId, CancellationToken ct)
    {
        var customer = await db.Customers.AsNoTracking().SingleAsync(c => c.Id == customerId, ct);

        var accounts = await db.Accounts.AsNoTracking()
            .Where(a => a.CustomerId == customerId)
            .Select(a => new { a.Id, a.Name, Type = a.Type.ToString(), Balance = Money.ToMajor(a.BalanceMinor) })
            .ToListAsync(ct);

        // Include the last 60 transactions per account (enough for the assistant to answer most questions
        // without hitting context-window limits).
        var accountIds = accounts.Select(a => a.Id).ToList();
        var entriesTasks = accountIds.Select(aid =>
            db.LedgerEntries.AsNoTracking()
                .Where(e => e.AccountId == aid)
                .OrderByDescending(e => e.BookedAtUtc).ThenByDescending(e => e.Id)
                .Take(60)
                .Select(e => new
                {
                    AccountId = e.AccountId,
                    e.BookedAtUtc,
                    e.Description,
                    e.Category,
                    Type = e.Direction.ToString().ToLower(),
                    Amount = Money.ToMajor(e.AmountMinor),
                })
                .ToListAsync(ct));
        var entries = (await Task.WhenAll(entriesTasks)).SelectMany(x => x).ToList();

        var data = new { Customer = customer.FullName, Accounts = accounts, Transactions = entries };
        return JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = false });
    }
}

/// <summary>
/// Wraps the LLM call. Configured by the "Assistant" section of appsettings.json.
/// When Provider is "Mock" (or no API key is present) it returns friendly mock answers
/// so the UI and tests work without any model access.
/// </summary>
public class AssistantService
{
    private readonly string _provider;
    private readonly string? _apiKey;
    private readonly string _model;
    private readonly IHttpClientFactory _httpFactory;
    private readonly ILogger<AssistantService> _logger;

    private const string SystemPrompt =
        "You are a helpful, read-only banking assistant. " +
        "Answer the customer's question using ONLY the financial data provided in the context block. " +
        "Do not make up balances or transactions. " +
        "Format currency as dollar amounts (e.g. $1,234.56). " +
        "If a question can't be answered from the data, say so clearly. " +
        "Never suggest moving money or changing account settings.";

    public AssistantService(IConfiguration config, IHttpClientFactory httpFactory, ILogger<AssistantService> logger)
    {
        var section = config.GetSection("Assistant");
        _provider = section["Provider"] ?? "Mock";
        _apiKey = section["AnthropicApiKey"];
        _model = section["AnthropicModel"] ?? "claude-haiku-4-5";
        _httpFactory = httpFactory;
        _logger = logger;
    }

    public async Task<ChatResponse> AskAsync(string contextJson, string question, CancellationToken ct)
    {
        if (_provider != "Anthropic" || string.IsNullOrWhiteSpace(_apiKey))
            return MockAnswer(question, contextJson);

        try
        {
            var userMessage = $"Customer data:\n<context>\n{contextJson}\n</context>\n\nCustomer question: {question}";

            var body = new
            {
                model = _model,
                max_tokens = 1024,
                system = SystemPrompt,
                messages = new[] { new { role = "user", content = userMessage } },
            };

            var http = _httpFactory.CreateClient("anthropic");
            var payload = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
            var response = await http.PostAsync("https://api.anthropic.com/v1/messages", payload, ct);
            response.EnsureSuccessStatusCode();

            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            var text = doc.RootElement.GetProperty("content")[0].GetProperty("text").GetString() ?? "";
            return new ChatResponse(text, Mocked: false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Anthropic API call failed, falling back to mock.");
            return MockAnswer(question, contextJson);
        }
    }

    private static ChatResponse MockAnswer(string question, string contextJson)
    {
        // Extract a balance or recent transaction from the context so mock replies look realistic.
        var q = question.ToLowerInvariant();
        if (q.Contains("balance"))
        {
            using var doc = JsonDocument.Parse(contextJson);
            var accounts = doc.RootElement.GetProperty("Accounts");
            var sb = new StringBuilder("Here are your current account balances:\n");
            foreach (var account in accounts.EnumerateArray())
                sb.AppendLine($"• {account.GetProperty("Name").GetString()}: ${account.GetProperty("Balance").GetDecimal():N2}");
            return new ChatResponse(sb.ToString().Trim(), Mocked: true);
        }

        return new ChatResponse(
            "I can see your recent transactions and account balances. Try asking something like:\n" +
            "• \"What is my checking balance?\"\n" +
            "• \"How much did I spend on groceries this month?\"\n" +
            "• \"Show my last five transactions.\"\n\n" +
            "(This reply is mocked — set Provider to Anthropic and add an API key to enable the real assistant.)",
            Mocked: true);
    }
}
