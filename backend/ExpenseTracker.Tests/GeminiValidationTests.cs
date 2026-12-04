using System.Text.Json;
using ExpenseTracker.Api.Services;
using ExpenseTracker.Api.Services.Ai;
using Xunit;

namespace ExpenseTracker.Tests;

/// <summary>The AI's reply is never trusted: every field is checked before it reaches the user.</summary>
public class GeminiValidationTests
{
    private static readonly DateOnly Today = new(2026, 12, 4);

    private static JsonElement Json(string text) => JsonDocument.Parse(text).RootElement;

    [Fact]
    public void Accepts_a_good_reply()
    {
        var p = GeminiAiService.Validate(
            Json("{\"amount\":450,\"category\":\"food\",\"description\":\"Swiggy dinner\",\"date\":\"2026-12-03\"}"), "x", Today);

        Assert.NotNull(p);
        Assert.Equal(450m, p!.Amount);
        Assert.Equal("Food", p.Category);                       // "food" is mapped onto the real category
        Assert.Equal("Swiggy dinner", p.Description);
        Assert.Equal(new DateOnly(2026, 12, 3), p.Date);
    }

    [Fact]
    public void Repairs_a_sloppy_reply()
    {
        var p = GeminiAiService.Validate(
            Json("{\"amount\":\"120.5\",\"category\":\"Groceries\",\"description\":\"\",\"date\":\"junk\"}"), "milk", Today);

        Assert.NotNull(p);
        Assert.Equal(120.5m, p!.Amount);                        // amount given as text
        Assert.Equal("Other", p.Category);                      // unknown category
        Assert.Equal("milk", p.Description);                    // empty description -> what the user typed
        Assert.Equal(Today, p.Date);                            // unreadable date -> today
    }

    [Fact]
    public void Reads_an_amount_with_a_thousands_separator()
    {
        var p = GeminiAiService.Validate(Json("{\"amount\":\"1,200\",\"category\":\"Bills\"}"), "x", Today);
        Assert.Equal(1200m, p!.Amount);
    }

    [Fact]
    public void Returns_null_when_there_is_no_amount()
    {
        Assert.Null(GeminiAiService.Validate(Json("{\"amount\":0,\"category\":\"Food\"}"), "x", Today));
        Assert.Null(GeminiAiService.Validate(Json("{\"category\":\"Food\"}"), "x", Today));
    }

    [Fact]
    public void Replaces_a_future_date_with_today()
    {
        var p = GeminiAiService.Validate(Json("{\"amount\":50,\"description\":\"a\",\"date\":\"2030-01-01\"}"), "x", Today);
        Assert.Equal(Today, p!.Date);
    }

    [Fact]
    public void An_unrealistic_amount_throws_so_the_app_falls_back_to_the_demo_parser()
    {
        Assert.Throws<InvalidOperationException>(() => GeminiAiService.Validate(Json("{\"amount\":99999999999}"), "x", Today));
    }

    [Fact]
    public void Normalizes_categories()
    {
        Assert.Equal("Travel", Categories.Normalize(" TRAVEL "));
        Assert.Equal("Other", Categories.Normalize(null));
        Assert.Equal("Other", Categories.Normalize("zzz"));
        Assert.True(Categories.IsValid("Food"));
        Assert.False(Categories.IsValid("food"));
        Assert.False(Categories.IsValid(null));
    }
}
