using ExpenseTracker.Api.Services;
using Xunit;

namespace ExpenseTracker.Tests;

public class DashboardTests
{
    private static DashboardCalculator.Row Row(int y, int m, int d, string category, decimal amount) =>
        new(new DateOnly(y, m, d), category, amount);

    private static readonly DashboardCalculator.Row[] Sample =
    [
        Row(2026, 12, 1, "Food", 300), Row(2026, 12, 2, "Food", 200), Row(2026, 12, 3, "Travel", 500),
        Row(2026, 11, 5, "Food", 400), Row(2026, 11, 20, "Bills", 600),
        Row(2026, 7, 1, "Food", 999),      // July is 5 months before December: still inside the 6-bar window
        Row(2026, 6, 30, "Food", 111),     // June: outside the window
    ];

    [Fact]
    public void Adds_up_the_chosen_month()
    {
        var d = DashboardCalculator.Build(Sample, new DateOnly(2026, 12, 15), 2000m);

        Assert.Equal("2026-12", d.Month);
        Assert.Equal(1000m, d.Total);
        Assert.Equal(3, d.ExpenseCount);
        Assert.Equal(1000m, d.PreviousMonthTotal);
        Assert.Equal(0.0, d.ChangePercent);
    }

    [Fact]
    public void Splits_by_category_and_percentages_add_up()
    {
        var d = DashboardCalculator.Build(Sample, new DateOnly(2026, 12, 15), null);

        Assert.Equal(2, d.ByCategory.Count);
        var sum = d.ByCategory.Sum(c => c.Percent);
        Assert.True(sum is > 99.9 and < 100.1);
    }

    [Fact]
    public void Always_gives_six_months_oldest_first_with_zeros_for_empty_months()
    {
        var d = DashboardCalculator.Build(Sample, new DateOnly(2026, 12, 15), null);

        Assert.Equal(6, d.LastSixMonths.Count);
        Assert.Equal("2026-07", d.LastSixMonths[0].Month);
        Assert.Equal("2026-12", d.LastSixMonths[5].Month);
        Assert.Equal(999m, d.LastSixMonths[0].Total);
        Assert.Equal(0m, d.LastSixMonths[1].Total);
        Assert.True(d.LastSixMonths.All(m => m.Month != "2026-06"));
    }

    [Fact]
    public void Handles_an_empty_month_and_the_year_boundary()
    {
        var d = DashboardCalculator.Build([], new DateOnly(2026, 1, 31), null);

        Assert.Equal(0m, d.Total);
        Assert.Null(d.TopCategory);
        Assert.Null(d.ChangePercent);                           // nothing last month, so no "percent change"
        Assert.Equal("none", d.Budget.Status);
        Assert.Equal("2025-08", d.LastSixMonths[0].Month);
        Assert.Equal("2026-01", d.LastSixMonths[5].Month);
    }

    [Fact]
    public void Works_out_the_change_from_last_month()
    {
        var up = DashboardCalculator.Build([Row(2026, 11, 1, "Food", 100), Row(2026, 12, 1, "Food", 150)], new DateOnly(2026, 12, 1), null);
        var down = DashboardCalculator.Build([Row(2026, 11, 1, "Food", 200), Row(2026, 12, 1, "Food", 150)], new DateOnly(2026, 12, 1), null);

        Assert.Equal(50.0, up.ChangePercent);
        Assert.Equal(-25.0, down.ChangePercent);
    }

    [Theory]
    [InlineData(null, 50, "none")]
    [InlineData(0, 50, "none")]
    [InlineData(1000, 799, "ok")]
    [InlineData(1000, 800, "warning")]                          // 80% is the first warning
    [InlineData(1000, 1000, "warning")]                         // exactly on budget is not "over" yet
    [InlineData(1000, 1000.01, "over")]
    public void Budget_status_thresholds(double? budget, double spent, string expected)
    {
        var status = DashboardCalculator.BuildBudget(budget is null ? null : (decimal)budget, (decimal)spent);
        Assert.Equal(expected, status.Status);
    }

    [Fact]
    public void Budget_remaining_goes_negative_when_over()
    {
        Assert.Equal(-200m, DashboardCalculator.BuildBudget(1000, 1200).Remaining);
    }

    [Fact]
    public void Parses_months()
    {
        Assert.True(ExpenseTracker.Api.Controllers.DashboardController.TryParseMonth("2026-02", out var start));
        Assert.Equal(new DateOnly(2026, 2, 1), start);
        Assert.False(ExpenseTracker.Api.Controllers.DashboardController.TryParseMonth("2026-13", out _));
        Assert.False(ExpenseTracker.Api.Controllers.DashboardController.TryParseMonth("abc", out _));
    }
}
