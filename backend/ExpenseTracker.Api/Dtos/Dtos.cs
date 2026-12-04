using System.ComponentModel.DataAnnotations;

namespace ExpenseTracker.Api.Dtos;

// ---------- Auth & profile ----------
public class RegisterRequest
{
    [Required, StringLength(80, MinimumLength = 2)]
    public string Name { get; set; } = "";

    [Required, EmailAddress, StringLength(200)]
    public string Email { get; set; } = "";

    [Required, StringLength(100, MinimumLength = 8)]
    public string Password { get; set; } = "";
}

public class LoginRequest
{
    [Required, EmailAddress]
    public string Email { get; set; } = "";

    [Required]
    public string Password { get; set; } = "";
}

public class AuthResponse
{
    public string Token { get; set; } = "";
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
}

public class ProfileDto
{
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public decimal? MonthlyBudget { get; set; }
}

public class UpdateProfileRequest
{
    [Required, StringLength(80, MinimumLength = 2)]
    public string Name { get; set; } = "";

    /// <summary>Only needed when changing the password.</summary>
    public string? CurrentPassword { get; set; }

    [StringLength(100, MinimumLength = 8)]
    public string? NewPassword { get; set; }
}

// ---------- Expenses ----------
public class ExpenseRequest
{
    [Range(0.01, 10_000_000)]
    public decimal Amount { get; set; }

    [Required]
    public string Category { get; set; } = "Other";

    [Required, StringLength(200, MinimumLength = 1)]
    public string Description { get; set; } = "";

    public DateOnly Date { get; set; }

    /// <summary>True when the category came from the AI "quick add" box.</summary>
    public bool CreatedByAi { get; set; }
}

public class ExpenseDto
{
    public int Id { get; set; }
    public decimal Amount { get; set; }
    public string Category { get; set; } = "";
    public string Description { get; set; } = "";
    public DateOnly Date { get; set; }
    public bool CreatedByAi { get; set; }
}

public class ExpenseListDto
{
    public List<ExpenseDto> Items { get; set; } = new();
    public int Total { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }

    /// <summary>Sum of ALL expenses matching the filter (not only this page).</summary>
    public decimal TotalAmount { get; set; }
}

public class ParseExpenseRequest
{
    [Required, StringLength(300, MinimumLength = 2)]
    public string Text { get; set; } = "";

    /// <summary>The user's local date, so "yesterday" means yesterday for them and not for the server's clock.</summary>
    public DateOnly? Today { get; set; }
}

public class ParsedExpenseDto
{
    public decimal Amount { get; set; }
    public string Category { get; set; } = "Other";
    public string Description { get; set; } = "";
    public DateOnly Date { get; set; }
    public string AiMode { get; set; } = "demo";
}

// ---------- Budget ----------
public class SetBudgetRequest
{
    /// <summary>Null or 0 removes the budget.</summary>
    [Range(0, 100_000_000)]
    public decimal? MonthlyBudget { get; set; }
}

public class BudgetDto
{
    public decimal? MonthlyBudget { get; set; }
}

public class BudgetStatusDto
{
    public decimal? Amount { get; set; }
    public decimal Spent { get; set; }
    public decimal? Remaining { get; set; }
    public double PercentUsed { get; set; }

    /// <summary>"none", "ok", "warning" (80% or more used) or "over".</summary>
    public string Status { get; set; } = "none";
}

// ---------- Dashboard ----------
public class CategoryTotalDto
{
    public string Category { get; set; } = "";
    public decimal Total { get; set; }
    public int Count { get; set; }
    public double Percent { get; set; }
}

public class MonthTotalDto
{
    /// <summary>Format "yyyy-MM".</summary>
    public string Month { get; set; } = "";
    public decimal Total { get; set; }
}

public class DashboardDto
{
    public string Month { get; set; } = "";
    public decimal Total { get; set; }
    public int ExpenseCount { get; set; }
    public decimal PreviousMonthTotal { get; set; }
    public double? ChangePercent { get; set; }
    public string? TopCategory { get; set; }
    public List<CategoryTotalDto> ByCategory { get; set; } = new();
    public List<MonthTotalDto> LastSixMonths { get; set; } = new();
    public BudgetStatusDto Budget { get; set; } = new();
}
