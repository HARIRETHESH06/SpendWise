namespace ExpenseTracker.Api.Services;

/// <summary>The fixed list of categories. One place, so the AI, the validation and the UI always agree.</summary>
public static class Categories
{
    public static readonly string[] All =
    [
        "Food", "Travel", "Shopping", "Bills", "Entertainment", "Health", "Education", "Other"
    ];

    public static bool IsValid(string? category) =>
        category is not null && All.Contains(category, StringComparer.Ordinal);

    /// <summary>Maps any text the AI returns onto a real category (case-insensitive), or "Other".</summary>
    public static string Normalize(string? category)
    {
        var match = All.FirstOrDefault(c => string.Equals(c, category?.Trim(), StringComparison.OrdinalIgnoreCase));
        return match ?? "Other";
    }
}
