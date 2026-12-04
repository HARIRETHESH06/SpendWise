namespace ExpenseTracker.Api.Services.Ai;

/// <summary>What the AI understood from a sentence like "Uber 220 yesterday".</summary>
public record ParsedExpense(decimal Amount, string Category, string Description, DateOnly Date);

/// <summary>
/// The only thing the controllers know about AI. Gemini, the offline demo and the fallback wrapper
/// all implement it, so the provider can be swapped without touching controller code.
/// </summary>
public interface IAiService
{
    /// <summary>"gemini" or "demo" - shown in the UI.</summary>
    string Mode { get; }

    /// <summary>Returns null when no amount can be found in the text.</summary>
    Task<ParsedExpense?> ParseExpenseAsync(string text, DateOnly today, CancellationToken ct);
}
