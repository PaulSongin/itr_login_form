using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using UserManagementApp.Data;
using UserManagementApp.Models;

namespace UserManagementApp.Middleware;

public sealed class UserStatusCheckMiddleware(RequestDelegate next)
{
    private static readonly string[] PublicPrefixes =
    [
        "/auth/login",
        "/auth/register",
        "/auth/confirmemail",
        "/auth/logout",
        "/home/error",
        "/lib/",
        "/css/",
        "/js/",
        "/favicon"
    ];

    public async Task InvokeAsync(HttpContext context, AppDbContext dbContext)
    {
        var path = context.Request.Path.Value ?? string.Empty;
        if (IsPublicPath(path))
        {
            await next(context);
            return;
        }

        if (context.User.Identity?.IsAuthenticated != true)
        {
            await next(context);
            return;
        }

        var idClaim = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(idClaim, out var userId))
        {
            await RedirectToLoginAsync(context, "invalid");
            return;
        }

        var user = await dbContext.Users
            .Where(u => u.Id == userId)
            .Select(u => new { u.Id, u.Status, u.LastActivityAt })
            .FirstOrDefaultAsync(context.RequestAborted);

        if (user is null)
        {
            await RedirectToLoginAsync(context, "deleted");
            return;
        }

        if (user.Status == UserStatus.Blocked)
        {
            await RedirectToLoginAsync(context, "blocked");
            return;
        }

        var now = DateTime.UtcNow;
        if (user.LastActivityAt is null || (now - user.LastActivityAt.Value).TotalMinutes >= 1)
        {
            await dbContext.Users
                .Where(u => u.Id == userId)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(u => u.LastActivityAt, now),
                    context.RequestAborted);
        }

        await next(context);
    }

    private static bool IsPublicPath(string path)
    {
        foreach (var prefix in PublicPrefixes)
        {
            if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static async Task RedirectToLoginAsync(HttpContext context, string reason)
    {
        await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        context.Response.Redirect($"/Auth/Login?reason={reason}");
    }
}
