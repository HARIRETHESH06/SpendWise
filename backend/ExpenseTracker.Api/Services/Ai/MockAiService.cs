using System.Globalization;
using System.Text.RegularExpressions;

namespace ExpenseTracker.Api.Services.Ai;

/// <summary>
/// Offline "demo" AI: finds the amount and date with regular expressions and the category with a keyword list.
/// It keeps the app fully usable with no API key and acts as the fallback when Gemini is down.
/// </summary>
public class MockAiService : IAiService
{
    public string Mode => "demo";

    private static readonly (string Category, string[] Keywords)[] KeywordMap =
    [
        ("Food", ["swiggy", "zomato", "food", "lunch", "dinner", "breakfast", "snack", "snacks", "coffee", "tea", "chai",
                  "cafe", "restaurant", "pizza", "burger", "biryani", "grocery", "groceries", "milk", "vegetables",
                  "fruits", "dominos", "kfc", "mcdonalds", "juice", "bakery", "meal", "ice cream", "starbucks"]),
        ("Travel", ["uber", "ola", "rapido", "bus", "metro", "train", "flight", "taxi", "cab", "auto", "petrol", "diesel",
                    "fuel", "toll", "parking", "irctc", "redbus", "ride", "trip", "hotel"]),
        ("Shopping", ["amazon", "flipkart", "myntra", "ajio", "meesho", "shirt", "shoes", "clothes", "dress", "jeans",
                      "mall", "shopping", "watch", "bag", "headphones", "gift", "tshirt", "sneakers"]),
        ("Bills", ["electricity", "water bill", "bill", "rent", "recharge", "wifi", "internet", "broadband", "mobile",
                   "gas", "emi", "insurance", "jio", "airtel", "postpaid", "dth", "maintenance"]),
        ("Entertainment", ["movie", "movies", "netflix", "spotify", "prime", "hotstar", "game", "games", "concert",
                           "cinema", "pvr", "party", "gaming", "youtube", "steam", "bgmi"]),
        ("Health", ["medicine", "medicines", "doctor", "hospital", "pharmacy", "medical", "gym", "apollo", "clinic",
                    "dentist", "tablets", "checkup", "lab", "vitamin", "vitamins"]),
        ("Education", ["course", "book", "books", "udemy", "coursera", "tuition", "fees", "fee", "exam", "college",
                       "school", "stationery", "pen", "notebook", "certification", "class"])
    ];

    private static readonly Regex IsoDate = new(@"\b(\d{4})-(\d{2})-(\d{2})\b", RegexOptions.Compiled);
    private static readonly Regex DaysAgo = new(@"\b(\d{1,3})\s+days?\s+ago\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex DayBeforeYesterday = new(@"\bday before yesterday\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex Yesterday = new(@"\byesterday\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex Today = new(@"\b(today|tonight|this morning|this evening)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // optional currency before, number with commas/decimals, optional "k" (thousands), optional currency after
    private static readonly Regex Money = new(
        @"(?:₹|\$|rs\.?|inr)?\s*(\d[\d,]*(?:\.\d+)?)\s*(k\b)?\s*(?:rs\b\.?|rupees|inr\b|/-)?",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex Currency = new(@"\b(?:rupees|rs\.?|inr)\b|[₹$]", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex TrailingFiller = new(@"\s+(?:for|on|at|to|of|with)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex LeadingFiller = new(
        @"^(?:i\s+)?(?:spent|paid|pay|bought|buy|for|on|at|to|a|an|the|some)\b\s*", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public Task<ParsedExpense?> ParseExpenseAsync(string text, DateOnly today, CancellationToken ct) =>
        Task.FromResult(Parse(text, today));

    /// <summary>The whole parser, as a plain method so it can be tested directly.</summary>
    public static ParsedExpense? Parse(string text, DateOnly today)
    {
        var rest = text.Trim();

        // 1) Date words first, so "2 days ago" is not mistaken for the amount "2".
        var date = today;
        if (TryTake(IsoDate, ref rest, m =>
            {
                var ok = DateOnly.TryParseExact(m.Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d);
                return ok && d <= today ? d : (DateOnly?)null;
            }, out var d1)) date = d1;
        else if (TryTake(DayBeforeYesterday, ref rest, _ => today.AddDays(-2), out var d2)) date = d2;
        else if (TryTake(Yesterday, ref rest, _ => today.AddDays(-1), out var d3)) date = d3;
        else if (TryTake(DaysAgo, ref rest, m => today.AddDays(-Math.Min(int.Parse(m.Groups[1].Value), 365)), out var d4)) date = d4;
        else TryTake(Today, ref rest, _ => today, out _);

        // 2) The amount: the first number in what is left.
        var money = Money.Match(rest);
        if (!money.Success) return null;

        var digits = money.Groups[1].Value.Replace(",", "");
        if (!decimal.TryParse(digits, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount)) return null;
        if (money.Groups[2].Success) amount *= 1000;
        amount = Math.Round(amount, 2);
        if (amount <= 0 || amount > 10_000_000) return null;

        rest = rest.Remove(money.Index, money.Length).Insert(money.Index, " ");

        // 3) The category: whichever list has the most keyword hits in the original text.
        var category = PickCategory(text);

        // 4) The description: what is left once the amount, date words and filler are removed.
        var description = Currency.Replace(rest, " ");
        description = Regex.Replace(description, @"\s+", " ").Trim(' ', '.', ',', '-', ':', ';');
        for (var i = 0; i < 3 && LeadingFiller.IsMatch(description); i++)      // "spent on food" -> "food"
            description = LeadingFiller.Replace(description, "").Trim(' ', '.', ',', '-', ':', ';');
        for (var i = 0; i < 3 && TrailingFiller.IsMatch(description); i++)     // "new shirt for" -> "new shirt"
            description = TrailingFiller.Replace(description, "").Trim(' ', '.', ',', '-', ':', ';');
        if (description.Length == 0) description = category == "Other" ? "Expense" : category;
        description = char.ToUpperInvariant(description[0]) + description[1..];
        if (description.Length > 200) description = description[..200];

        return new ParsedExpense(amount, category, description, date);
    }

    public static string PickCategory(string text)
    {
        var lower = text.ToLowerInvariant();
        var best = "Other";
        var bestHits = 0;
        foreach (var (category, keywords) in KeywordMap)
        {
            var hits = keywords.Count(k => Regex.IsMatch(lower, $@"\b{Regex.Escape(k)}\b"));
            if (hits > bestHits) { best = category; bestHits = hits; }
        }
        return best;
    }

    // Finds a pattern, converts it to a date, and removes it from the text when it is valid.
    private static bool TryTake(Regex pattern, ref string text, Func<Match, DateOnly?> toDate, out DateOnly date)
    {
        date = default;
        var m = pattern.Match(text);
        if (!m.Success) return false;
        var value = toDate(m);
        if (value is null) return false;
        date = value.Value;
        text = text.Remove(m.Index, m.Length).Insert(m.Index, " ");
        return true;
    }
}
