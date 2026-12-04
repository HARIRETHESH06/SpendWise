using System.Security.Claims;
using ExpenseTracker.Api.Data;
using ExpenseTracker.Api.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class BudgetController(AppDbContext db) : ControllerBase
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<ActionResult<BudgetDto>> Get(CancellationToken ct)
    {
        var userId = UserId;
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null) return NotFound();
        return new BudgetDto { MonthlyBudget = user.MonthlyBudget };
    }

    /// <summary>Set the monthly budget. Send null or 0 to remove it.</summary>
    [HttpPut]
    public async Task<ActionResult<BudgetDto>> Set(SetBudgetRequest req, CancellationToken ct)
    {
        var userId = UserId;
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null) return NotFound();

        user.MonthlyBudget = req.MonthlyBudget is > 0 ? Math.Round(req.MonthlyBudget.Value, 2) : null;
        await db.SaveChangesAsync(ct);

        return new BudgetDto { MonthlyBudget = user.MonthlyBudget };
    }
}
