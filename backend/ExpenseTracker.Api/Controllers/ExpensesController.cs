using System.Security.Claims;
using System.Text;
using ExpenseTracker.Api.Data;
using ExpenseTracker.Api.Dtos;
using ExpenseTracker.Api.Models;
using ExpenseTracker.Api.Services;
using ExpenseTracker.Api.Services.Ai;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class ExpensesController(AppDbContext db, IAiService ai) : ControllerBase
{
    // The user id comes from the validated JWT, never from the request body or URL.
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    /// <summary>List your expenses with optional filters. Newest first, paged.</summary>
    [HttpGet]
    public async Task<ActionResult<ExpenseListDto>> List(
        [FromQuery] string? category, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromQuery] string? month, [FromQuery] string? search,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        var query = Filter(UserId, category, from, to, month, search, out var error);
        if (query is null) return BadRequest(new ProblemDetails { Title = error });

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var total = await query.CountAsync(ct);
        var totalAmount = await query.SumAsync(e => e.Amount, ct);
        var items = await query
            .OrderByDescending(e => e.Date).ThenByDescending(e => e.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(ct);

        return new ExpenseListDto
        {
            Items = items.Select(ToDto).ToList(),
            Total = total,
            Page = page,
            PageSize = pageSize,
            TotalAmount = totalAmount
        };
    }

    [HttpPost]
    public async Task<ActionResult<ExpenseDto>> Create(ExpenseRequest req, CancellationToken ct)
    {
        var problem = Validate(req);
        if (problem is not null) return BadRequest(new ProblemDetails { Title = problem });

        var expense = new Expense { UserId = UserId };
        Apply(expense, req);
        db.Expenses.Add(expense);
        await db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(Get), new { id = expense.Id }, ToDto(expense));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ExpenseDto>> Get(int id, CancellationToken ct)
    {
        var userId = UserId;
        var expense = await db.Expenses.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id && e.UserId == userId, ct);
        return expense is null ? NotFound() : ToDto(expense);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<ExpenseDto>> Update(int id, ExpenseRequest req, CancellationToken ct)
    {
        var problem = Validate(req);
        if (problem is not null) return BadRequest(new ProblemDetails { Title = problem });

        // Filtering by UserId as well means you cannot edit someone else's expense by guessing its id.
        var userId = UserId;
        var expense = await db.Expenses.FirstOrDefaultAsync(e => e.Id == id && e.UserId == userId, ct);
        if (expense is null) return NotFound();

        Apply(expense, req);
        await db.SaveChangesAsync(ct);
        return ToDto(expense);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var userId = UserId;
        var expense = await db.Expenses.FirstOrDefaultAsync(e => e.Id == id && e.UserId == userId, ct);
        if (expense is null) return NotFound();

        db.Expenses.Remove(expense);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>
    /// "Quick add": turns text like "Swiggy 450" into amount, category, description and date.
    /// It does NOT save anything - the user checks the result first and then saves it with POST /api/expenses.
    /// </summary>
    [HttpPost("parse")]
    public async Task<ActionResult<ParsedExpenseDto>> Parse(ParseExpenseRequest req, CancellationToken ct)
    {
        var parsed = await ai.ParseExpenseAsync(req.Text.Trim(), TodayFor(req.Today), ct);
        if (parsed is null)
            return BadRequest(new ProblemDetails { Title = "I couldn't find an amount. Try something like \"Swiggy 450\"." });

        return new ParsedExpenseDto
        {
            Amount = parsed.Amount,
            Category = parsed.Category,
            Description = parsed.Description,
            Date = parsed.Date,
            AiMode = ai.Mode
        };
    }

    /// <summary>Download the (filtered) expenses as a CSV file that opens in Excel.</summary>
    [HttpGet("export")]
    public async Task<IActionResult> Export(
        [FromQuery] string? category, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromQuery] string? month, [FromQuery] string? search, CancellationToken ct)
    {
        var query = Filter(UserId, category, from, to, month, search, out var error);
        if (query is null) return BadRequest(new ProblemDetails { Title = error });

        var rows = await query.OrderBy(e => e.Date).ThenBy(e => e.Id).ToListAsync(ct);

        // A UTF-8 "byte order mark" at the start makes Excel show characters like the rupee sign correctly.
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(CsvWriter.Build(rows))).ToArray();
        return File(bytes, "text/csv", $"expenses-{DateTime.UtcNow:yyyyMMdd}.csv");
    }

    // ------------------------------------------------------------------ helpers

    /// <summary>Builds the "this user's expenses, with these filters" query. Returns null (and an error) for bad input.</summary>
    private IQueryable<Expense>? Filter(int userId, string? category, DateOnly? from, DateOnly? to,
        string? month, string? search, out string error)
    {
        error = "";
        var query = db.Expenses.AsNoTracking().Where(e => e.UserId == userId);

        if (!string.IsNullOrWhiteSpace(category))
        {
            if (!Categories.IsValid(category)) { error = "Unknown category."; return null; }
            query = query.Where(e => e.Category == category);
        }

        if (!string.IsNullOrWhiteSpace(month))
        {
            if (!DashboardController.TryParseMonth(month, out var start)) { error = "Month must look like 2026-12."; return null; }
            var end = start.AddMonths(1).AddDays(-1);
            query = query.Where(e => e.Date >= start && e.Date <= end);
        }

        if (from is not null) query = query.Where(e => e.Date >= from.Value);
        if (to is not null) query = query.Where(e => e.Date <= to.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(e => e.Description.ToLower().Contains(term));
        }

        return query;
    }

    private static string? Validate(ExpenseRequest req)
    {
        if (!Categories.IsValid(req.Category)) return "Please choose one of the listed categories.";
        if (string.IsNullOrWhiteSpace(req.Description)) return "Please add a short description.";
        if (req.Date == default) return "Please choose a date.";

        // Allow up to tomorrow so a user whose clock is ahead of the server's (e.g. India vs UTC) is not blocked.
        if (req.Date > DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1)) return "The date cannot be in the future.";
        return null;
    }

    private static void Apply(Expense e, ExpenseRequest req)
    {
        e.Amount = Math.Round(req.Amount, 2);
        e.Category = req.Category;
        e.Description = req.Description.Trim();
        e.Date = req.Date;
        e.CreatedByAi = req.CreatedByAi;
    }

    /// <summary>Use the user's own "today" when it is plausible (within a day of the server's), otherwise the server's.</summary>
    private static DateOnly TodayFor(DateOnly? clientToday)
    {
        var server = DateOnly.FromDateTime(DateTime.UtcNow);
        return clientToday is { } c && Math.Abs(c.DayNumber - server.DayNumber) <= 1 ? c : server;
    }

    private static ExpenseDto ToDto(Expense e) => new()
    {
        Id = e.Id,
        Amount = e.Amount,
        Category = e.Category,
        Description = e.Description,
        Date = e.Date,
        CreatedByAi = e.CreatedByAi
    };
}
