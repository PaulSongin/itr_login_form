using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using UserManagementApp.Data;
using UserManagementApp.Models;
using UserManagementApp.Models.ViewModels;
using UserManagementApp.Services;

namespace UserManagementApp.Controllers;

public sealed class AuthController(
    AppDbContext dbContext,
    IPasswordHasher<User> passwordHasher,
    IEmailQueue emailQueue) : Controller
{
    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login(string? reason = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Users");
        }

        if (reason == "blocked")
        {
            TempData["Error"] = "Your account has been blocked. Please contact an administrator.";
        }
        else if (reason == "deleted")
        {
            TempData["Error"] = "Your account has been deleted. You may register again.";
        }

        return View(new LoginViewModel());
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var normalizedEmail = NormalizeEmail(model.Email);
        var user = await dbContext.Users
            .FirstOrDefaultAsync(u => u.Email == normalizedEmail);

        if (user is null)
        {
            ModelState.AddModelError(string.Empty, "Invalid e-mail or password.");
            return View(model);
        }

        var verifyResult = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, model.Password);
        if (verifyResult == PasswordVerificationResult.Failed)
        {
            ModelState.AddModelError(string.Empty, "Invalid e-mail or password.");
            return View(model);
        }

        if (user.Status == UserStatus.Blocked)
        {
            ModelState.AddModelError(string.Empty, "Your account is blocked and cannot sign in.");
            return View(model);
        }

        var now = DateTime.UtcNow;
        user.LastLoginAt = now;
        user.LastActivityAt = now;
        await dbContext.SaveChangesAsync();

        await SignInUserAsync(user, model.RememberMe);
        return RedirectToAction("Index", "Users");
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult Register()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Users");
        }

        return View(new RegisterViewModel());
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var normalizedEmail = NormalizeEmail(model.Email);
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        var now = DateTime.UtcNow;

        var user = new User
        {
            Name = model.Name.Trim(),
            Email = normalizedEmail,
            Status = UserStatus.Unverified,
            CreatedAt = now,
            EmailConfirmationToken = token
        };
        user.PasswordHash = passwordHasher.HashPassword(user, model.Password);

        dbContext.Users.Add(user);

        try
        {
            await dbContext.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (IsUniqueEmailViolation(ex))
        {
            ModelState.AddModelError(nameof(model.Email), "A user with this e-mail address already exists.");
            return View(model);
        }

        var confirmUrl = Url.Action(
            nameof(ConfirmEmail),
            "Auth",
            new { token },
            Request.Scheme) ?? $"/Auth/ConfirmEmail?token={token}";

        await emailQueue.EnqueueAsync(new EmailJob(user.Email, user.Name, confirmUrl));

        TempData["Success"] = "Registration successful! A confirmation e-mail is being sent. You can sign in right away.";
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> ConfirmEmail(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            TempData["Error"] = "Confirmation link is invalid.";
            return RedirectToAction(nameof(Login));
        }

        var user = await dbContext.Users
            .FirstOrDefaultAsync(u => u.EmailConfirmationToken == token);

        if (user is null)
        {
            TempData["Error"] = "Confirmation link is invalid or has already been used.";
            return RedirectToAction(nameof(Login));
        }

        if (user.Status == UserStatus.Unverified)
        {
            user.Status = UserStatus.Active;
        }

        user.EmailConfirmationToken = null;
        await dbContext.SaveChangesAsync();

        TempData["Success"] = user.Status == UserStatus.Blocked
            ? "E-mail confirmed, but your account remains blocked."
            : "E-mail confirmed successfully! Your account is now active.";

        return RedirectToAction(User.Identity?.IsAuthenticated == true ? "Index" : nameof(Login),
            User.Identity?.IsAuthenticated == true ? "Users" : null);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    private async Task SignInUserAsync(User user, bool rememberMe)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Name),
            new(ClaimTypes.Email, user.Email)
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties
            {
                IsPersistent = rememberMe
            });
    }

    private static string NormalizeEmail(string email)
        => email.Trim().ToLowerInvariant();

    private static bool IsUniqueEmailViolation(DbUpdateException ex)
        => ex.InnerException is PostgresException pgEx
           && pgEx.SqlState == PostgresErrorCodes.UniqueViolation;
}
