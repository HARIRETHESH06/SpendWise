using ExpenseTracker.Api.Dtos;

namespace ExpenseTracker.Api.Services;

/// <summary>
/// Turns a list of expenses into the numbers the dashboard shows.
/// It is plain code with no database in it, so it is easy to unit test.
/// </summary>
public static class DashboardCalculator
{
    public const double WarningPercent = 80;

    public readonly record struct Row(DateOnly Date, string Category, decimal Amount);

    /// <param name="rows">All the user's expenses from the last 6 months up to the end of the chosen month.</param>
    /// <param name="month">Any date inside the month to report on.</param>
    /// <param name="budget">The user's monthly budget, or null.</param>
    public static DashboardDto Build(IEnumerable<Row> rows, DateOnly month, decimal? budget)
    {
        var list = rows.ToList();
        var start = new DateOnly(month.Year, month.Month, 1);

        var thisMonth = list.Where(r => SameMonth(r.Date, start)).ToList();
        var total = thisMonth.Sum(r => r.Amount);
        var prevTotal = list.Where(r => SameMonth(r.Date, start.AddMonths(-1))).Sum(r => r.Amount);

        var byCategory = thisMonth
            .GroupBy(r => r.Category)
            .Select(g => new CategoryTotalDto
            {
                Category = g.Key,
                Total = g.Sum(r => r.Amount),
                Count = g.Count(),
                Percent = total > 0 ? Math.Round((double)(g.Sum(r => r.Amount) / total) * 100, 1) : 0
            })
            .OrderByDescending(c => c.Total)
            .ToList();

        // Always 6 bars, oldest first, with 0 for months that have no expenses.
        var months = Enumerable.Range(0, 6)
            .Select(i => start.AddMonths(i - 5))
            .Select(m => new MonthTotalDto
            {
                Month = $"{m.Year:D4}-{m.Month:D2}",
                Total = list.Where(r => SameMonth(r.Date, m)).Sum(r => r.Amount)
            })
            .ToList();

        return new DashboardDto
        {
            Month = $"{start.Year:D4}-{start.Month:D2}",
            Total = total,
            ExpenseCount = thisMonth.Count,
            PreviousMonthTotal = prevTotal,
            // null when there is nothing to compare against (avoids a meaningless "+infinity%")
            ChangePercent = prevTotal > 0 ? Math.Round((double)((total - prevTotal) / prevTotal) * 100, 1) : null,
            TopCategory = byCategory.FirstOrDefault()?.Category,
            ByCategory = byCategory,
            LastSixMonths = months,
            Budget = BuildBudget(budget, total)
        };
    }

    public static BudgetStatusDto BuildBudget(decimal? budget, decimal spent)
    {
        if (budget is null or <= 0)
            return new BudgetStatusDto { Amount = null, Spent = spent, Status = "none" };

        var percent = Math.Round((double)(spent / budget.Value) * 100, 1);
        var status = spent > budget.Value ? "over" : percent >= WarningPercent ? "warning" : "ok";
        return new BudgetStatusDto
        {
            Amount = budget,
            Spent = spent,
            Remaining = budget.Value - spent,
            PercentUsed = percent,
            Status = status
        };
    }

    private static bool SameMonth(DateOnly d, DateOnly monthStart) =>
        d.Year == monthStart.Year && d.Month == monthStart.Month;
}
