namespace ExpenseTracker.Api.Services.Ai;

/// <summary>
/// The IAiService the app actually uses. Uses Gemini when an API key is configured and quietly falls back
/// to the offline demo parser if Gemini fails (quota, network, bad JSON), so adding an expense never breaks.
/// </summary>
public class ResilientAiService(
    GeminiAiService gemini,
    MockAiService mock,
    ILogger<ResilientAiService> logger) : IAiService
{
    public string Mode => gemini.IsConfigured ? "gemini" : "demo";

    public async Task<ParsedExpense?> ParseExpenseAsync(string text, DateOnly today, CancellationToken ct)
    {
        if (gemini.IsConfigured)
        {
            try
            {
                return await gemini.ParseExpenseAsync(text, today, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Gemini expense parsing failed; using the demo parser.");
            }
        }
        return await mock.ParseExpenseAsync(text, today, ct);
    }
}
