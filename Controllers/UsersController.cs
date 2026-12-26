using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UserManagementApp.Data;
using UserManagementApp.Models;
using UserManagementApp.Models.ViewModels;

namespace UserManagementApp.Controllers;

[Authorize]
public sealed class UsersController(AppDbContext dbContext) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? search = null)
    {
        var query = dbContext.Users.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{search.Trim()}%";
            query = query.Where(u =>
                EF.Functions.ILike(u.Name, pattern) ||
                EF.Functions.ILike(u.Email, pattern));
        }

        var users = await query
            .OrderByDescending(u => u.LastLoginAt ?? DateTime.MinValue)
            .ThenByDescending(u => u.CreatedAt)
            .Select(u => new UserRowViewModel
            {
                Id = u.Id,
                Name = u.Name,
                Email = u.Email,
                Status = u.Status,
                CreatedAt = u.CreatedAt,
                LastLoginAt = u.LastLoginAt,
                LastActivityAt = u.LastActivityAt
            })
            .ToListAsync();

        var viewModel = new UserManagementViewModel
        {
            Users = users,
            Search = search?.Trim(),
            CurrentUserId = GetCurrentUserId()
        };

        return View(viewModel);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Block([FromForm] int[] ids)
    {
        if (ids.Length == 0)
        {
            TempData["Error"] = "Select at least one user to block.";
            return RedirectToAction(nameof(Index));
        }

        var updated = await dbContext.Users
            .Where(u => ids.Contains(u.Id))
            .ExecuteUpdateAsync(setters => setters.SetProperty(u => u.Status, UserStatus.Blocked));

        if (ids.Contains(GetCurrentUserId()))
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Login", "Auth", new { reason = "blocked" });
        }

        TempData["Success"] = $"Blocked {updated} user(s).";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Unblock([FromForm] int[] ids)
    {
        if (ids.Length == 0)
        {
            TempData["Error"] = "Select at least one user to unblock.";
            return RedirectToAction(nameof(Index));
        }

        var updatedUnverified = await dbContext.Users
            .Where(u => ids.Contains(u.Id) && u.Status == UserStatus.Blocked && u.EmailConfirmationToken != null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(u => u.Status, UserStatus.Unverified));

        var updatedActive = await dbContext.Users
            .Where(u => ids.Contains(u.Id) && u.Status == UserStatus.Blocked && u.EmailConfirmationToken == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(u => u.Status, UserStatus.Active));

        var total = updatedUnverified + updatedActive;
        TempData["Success"] = total > 0
            ? $"Unblocked {total} user(s)."
            : "Selected user(s) were not blocked.";

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete([FromForm] int[] ids)
    {
        if (ids.Length == 0)
        {
            TempData["Error"] = "Select at least one user to delete.";
            return RedirectToAction(nameof(Index));
        }

        var deleted = await dbContext.Users
            .Where(u => ids.Contains(u.Id))
            .ExecuteDeleteAsync();

        if (ids.Contains(GetCurrentUserId()))
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Login", "Auth", new { reason = "deleted" });
        }

        TempData["Success"] = $"Deleted {deleted} user(s).";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteUnverified()
    {
        var currentUserId = GetCurrentUserId();
        var deletedSelf = await dbContext.Users
            .AnyAsync(u => u.Id == currentUserId && u.Status == UserStatus.Unverified);

        var deleted = await dbContext.Users
            .Where(u => u.Status == UserStatus.Unverified)
            .ExecuteDeleteAsync();

        if (deletedSelf)
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Login", "Auth", new { reason = "deleted" });
        }

        TempData["Success"] = deleted > 0
            ? $"Deleted {deleted} unverified user(s)."
            : "No unverified users found.";

        return RedirectToAction(nameof(Index));
    }

    private int GetCurrentUserId()
    {
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(claim, out var id) ? id : 0;
    }
}
