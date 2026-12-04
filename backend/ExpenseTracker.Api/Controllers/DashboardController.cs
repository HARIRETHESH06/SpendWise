using System.Globalization;
using System.Security.Claims;
using ExpenseTracker.Api.Data;
using ExpenseTracker.Api.Dtos;
using ExpenseTracker.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class DashboardController(AppDbContext db) : ControllerBase
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    /// <summary>Totals, category split, 6-month trend and budget status for one month ("yyyy-MM", default: this month).</summary>
    [HttpGet]
    public async Task<ActionResult<DashboardDto>> Get([FromQuery] string? month, CancellationToken ct)
    {
        DateOnly monthStart;
        if (string.IsNullOrWhiteSpace(month))
        {
            var now = DateOnly.FromDateTime(DateTime.UtcNow);
            monthStart = new DateOnly(now.Year, now.Month, 1);
        }
        else if (!TryParseMonth(month, out monthStart))
        {
            return BadRequest(new ProblemDetails { Title = "Month must look like 2026-12." });
        }

        var userId = UserId;
        var windowStart = monthStart.AddMonths(-5);                       // 6 months in total, so the chart has 6 bars
        var windowEnd = monthStart.AddMonths(1).AddDays(-1);

        var rows = await db.Expenses.AsNoTracking()
            .Where(e => e.UserId == userId && e.Date >= windowStart && e.Date <= windowEnd)
            .Select(e => new { e.Date, e.Category, e.Amount })
            .ToListAsync(ct);

        var budget = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.MonthlyBudget)
            .FirstOrDefaultAsync(ct);

        var dto = DashboardCalculator.Build(
            rows.Select(r => new DashboardCalculator.Row(r.Date, r.Category, r.Amount)),
            monthStart,
            budget);

        return dto;
    }

    public static bool TryParseMonth(string text, out DateOnly monthStart)
    {
        monthStart = default;
        if (!DateTime.TryParseExact(text.Trim(), "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
            return false;
        monthStart = new DateOnly(dt.Year, dt.Month, 1);
        return true;
    }
}
