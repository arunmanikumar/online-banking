using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace OnlineBanking.Api.Auth;

/// <summary>
/// Server-side session store for cookie authentication.
///
/// By default ASP.NET Core puts the whole encrypted identity inside the cookie, which means "sign out"
/// only deletes the browser's copy: a stolen copy of the cookie would keep working until it expires.
/// With a ticket store the cookie holds only a random session id; the identity lives here on the server.
/// Signing out removes the entry, so the session is truly over even if the cookie was copied.
///
/// In production you would back this with Redis or a database so sessions survive restarts and
/// work across several server instances.
/// </summary>
public class InMemoryTicketStore(IMemoryCache cache) : ITicketStore
{
    private const string KeyPrefix = "session:";

    public Task<string> StoreAsync(AuthenticationTicket ticket)
    {
        var key = Guid.NewGuid().ToString("N");
        Put(key, ticket);
        return Task.FromResult(key);
    }

    public Task RenewAsync(string key, AuthenticationTicket ticket)
    {
        Put(key, ticket);
        return Task.CompletedTask;
    }

    public Task<AuthenticationTicket?> RetrieveAsync(string key) =>
        Task.FromResult(cache.Get<AuthenticationTicket>(KeyPrefix + key));

    public Task RemoveAsync(string key)
    {
        cache.Remove(KeyPrefix + key);
        return Task.CompletedTask;
    }

    private void Put(string key, AuthenticationTicket ticket)
    {
        var options = new MemoryCacheEntryOptions();
        if (ticket.Properties.ExpiresUtc is { } expires) options.SetAbsoluteExpiration(expires);
        cache.Set(KeyPrefix + key, ticket, options);
    }
}

/// <summary>Wires the ticket store into the cookie options once DI is available.</summary>
public class ConfigureTicketStore(ITicketStore store) : IPostConfigureOptions<CookieAuthenticationOptions>
{
    public void PostConfigure(string? name, CookieAuthenticationOptions options) => options.SessionStore = store;
}
