using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using OnlineBanking.Api.Auth;
using OnlineBanking.Api.Data;
using OnlineBanking.Api.Domain;

namespace OnlineBanking.Api.Features.Auth;

public record LoginRequest(
    [Required][StringLength(50)] string Username,
    [Required][StringLength(100)] string Password);

public record CurrentUserResponse(Guid Id, string Username, string FullName);

[ApiController]
[Route("api/auth")]
public class AuthController(BankDbContext db, IPasswordHasher<Customer> hasher) : ControllerBase
{
    // A real hash of a random password. Used when the username does not exist so that a failed login
    // takes the same time either way; otherwise response timing would reveal which usernames are valid.
    private static readonly string DummyHash =
        new PasswordHasher<Customer>().HashPassword(new Customer(), Guid.NewGuid().ToString());

    /// <summary>Signs in and sets an HttpOnly session cookie.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    [ProducesResponseType<CurrentUserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var username = request.Username.Trim().ToLowerInvariant();
        var customer = await db.Customers.AsNoTracking().SingleOrDefaultAsync(c => c.Username == username);

        var hash = customer?.PasswordHash ?? DummyHash;
        var result = hasher.VerifyHashedPassword(customer ?? new Customer(), hash, request.Password);

        if (customer is null || result == PasswordVerificationResult.Failed)
        {
            // Same message for "no such user" and "wrong password", so attackers can't enumerate users.
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Incorrect username or password.");
        }

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, customer.Id.ToString()),
            new Claim(ClaimTypes.Name, customer.Username),
            new Claim("full_name", customer.FullName),
        };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);

        return Ok(new CurrentUserResponse(customer.Id, customer.Username, customer.FullName));
    }

    /// <summary>Ends the session on the server and clears the cookie.</summary>
    [HttpPost("logout")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return NoContent();
    }

    /// <summary>Who is signed in. The frontend calls this on load to restore the session.</summary>
    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType<CurrentUserResponse>(StatusCodes.Status200OK)]
    public IActionResult Me() => Ok(new CurrentUserResponse(
        User.GetCustomerId(),
        User.FindFirstValue(ClaimTypes.Name)!,
        User.FindFirstValue("full_name")!));
}
