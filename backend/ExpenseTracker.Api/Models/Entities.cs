namespace ExpenseTracker.Api.Models;

public class User
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";

    /// <summary>Optional monthly spending limit. Null means "no budget set".</summary>
    public decimal? MonthlyBudget { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<Expense> Expenses { get; set; } = new();
}

public class Expense
{
    public int Id { get; set; }

    /// <summary>The owner. Every query filters by this, so users can never see each other's data.</summary>
    public int UserId { get; set; }
    public User? User { get; set; }

    public decimal Amount { get; set; }
    public string Category { get; set; } = "Other";
    public string Description { get; set; } = "";

    /// <summary>The day the money was spent (no time of day needed).</summary>
    public DateOnly Date { get; set; }

    /// <summary>True when the category was suggested by the AI from typed text.</summary>
    public bool CreatedByAi { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
