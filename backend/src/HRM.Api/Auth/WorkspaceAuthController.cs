using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Security.Cryptography;
using HRM.Next.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HRM.Next.Api.Auth;

public sealed record WorkspaceRequest([Required, StringLength(160)] string Path);
public sealed record WorkspaceCode(string Code);

public sealed class WorkspaceCodes(TimeProvider clock)
{
    public sealed record Ticket(ClaimsPrincipal Principal, string Path, DateTimeOffset ExpiresAt);
    private readonly Dictionary<string, Ticket> tickets = new(StringComparer.Ordinal);

    public string? Issue(ClaimsPrincipal principal, string path)
    {
        var now = clock.GetUtcNow();
        lock (tickets)
        {
            foreach (var key in tickets.Where(pair => pair.Value.ExpiresAt <= now).Select(pair => pair.Key).ToArray())
                tickets.Remove(key);

            if (tickets.Count >= 256) return null;
            var code = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            tickets.Add(code, new Ticket(principal.Clone(), path, now.AddSeconds(60)));
            return code;
        }
    }

    public Ticket? Consume(string code)
    {
        if (code.Length != 64) return null;
        lock (tickets)
            return tickets.Remove(code, out var ticket) && clock.GetUtcNow() < ticket.ExpiresAt ? ticket : null;
    }
}

[ApiController, RequireHttps, EnableRateLimiting("auth"), Route("api/v1/auth/workspace")]
public sealed class WorkspaceAuthController(WorkspaceCodes codes, AccountService accounts, TimeProvider clock) : ControllerBase
{
    private static readonly HashSet<string> AllowedPaths = new(StringComparer.Ordinal)
    {
        "/", "/personnel", "/organization", "/recruitment", "/recruitment?tab=jobs",
        "/recruitment?tab=candidates", "/recruitment?tab=interviews", "/performance", "/my-performance", "/admin",
        "/attendance", "/attendance/networks", "/leave", "/payroll", "/payroll?tab=adjustments", "/payroll/desktop-archive",
        "/help", "/calendar", "/audit",
    };

    [HttpPost("issue"), Authorize]
    public async Task<ActionResult<WorkspaceCode>> Issue(WorkspaceRequest request)
    {
        Response.Headers.CacheControl = "no-store";
        if (!Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return Unauthorized();
        var bearer = await HttpContext.AuthenticateAsync(IdentityConstants.BearerScheme);
        if (!bearer.Succeeded || bearer.Principal is null) return Unauthorized();
        if (!AllowedPaths.Contains(request.Path)) return BadRequest();
        var code = codes.Issue(bearer.Principal, request.Path);
        return code is null ? StatusCode(429) : new WorkspaceCode(code);
    }

    [HttpGet("exchange"), AllowAnonymous]
    public async Task<IActionResult> Exchange(CancellationToken token)
    {
        Response.Headers.CacheControl = "no-store";
        var ticket = codes.Consume(Request.Headers["X-Hrm-Workspace-Code"].ToString());
        if (ticket is null || !await accounts.IsValidAsync(ticket.Principal, token)) return Unauthorized();
        await HttpContext.SignInAsync(IdentityConstants.ApplicationScheme, ticket.Principal,
            new AuthenticationProperties { IsPersistent = false, ExpiresUtc = clock.GetUtcNow().AddHours(8), AllowRefresh = false });
        return LocalRedirect(ticket.Path);
    }
}
