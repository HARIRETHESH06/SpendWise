using ExpenseTracker.Api.Models;
using ExpenseTracker.Api.Services;
using Xunit;

namespace ExpenseTracker.Tests;

public class CsvTests
{
    [Fact]
    public void Writes_a_header_and_one_line_per_expense()
    {
        var csv = CsvWriter.Build([
            new Expense { Date = new DateOnly(2026, 12, 2), Description = "Lunch, with \"friends\"", Category = "Food", Amount = 300m },
        ]);
        var lines = csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal("Date,Description,Category,Amount", lines[0]);
        Assert.Equal("2026-12-02,\"Lunch, with \"\"friends\"\"\",\"Food\",300.00", lines[1]);   // commas and quotes escaped
    }

    [Fact]
    public void Neutralises_spreadsheet_formulas()
    {
        // Excel would run a cell starting with = + - @ as a formula ("CSV injection"). We prefix an apostrophe.
        Assert.Equal("\"'=HYPERLINK(\"\"x\"\")\"", CsvWriter.Cell("=HYPERLINK(\"x\")"));
        Assert.StartsWith("\"'+", CsvWriter.Cell("+1"));
        Assert.StartsWith("\"'-", CsvWriter.Cell("-1"));
        Assert.StartsWith("\"'@", CsvWriter.Cell("@a"));
    }

    [Fact]
    public void Is_safe_with_null()
    {
        Assert.Equal("\"\"", CsvWriter.Cell(null));
    }
}

public class ConnectionStringTests
{
    [Fact]
    public void Converts_a_neon_url_to_the_form_npgsql_wants()
    {
        var result = ConnectionStringHelper.Normalize(
            "postgresql://neondb_owner:npg_AbC123@ep-cool-sea-123.ap-southeast-1.aws.neon.tech/neondb?sslmode=require&channel_binding=require");

        Assert.Equal(
            "Host=ep-cool-sea-123.ap-southeast-1.aws.neon.tech;Port=5432;Database=neondb;Username=neondb_owner;Password=npg_AbC123;SSL Mode=Require",
            result);
    }

    [Fact]
    public void Decodes_and_quotes_special_characters_in_the_password()
    {
        var result = ConnectionStringHelper.Normalize("postgres://me:p%40ss%3Bword@localhost:5433/mydb");
        Assert.Equal("Host=localhost;Port=5433;Database=mydb;Username=me;Password=\"p@ss;word\"", result);   // no SSL for localhost
    }

    [Fact]
    public void Leaves_a_normal_connection_string_alone()
    {
        const string text = "Host=h;Database=d;Username=u;Password=p;SSL Mode=Require";
        Assert.Equal(text, ConnectionStringHelper.Normalize(text));
    }

    [Fact]
    public void Gives_a_helpful_error_for_an_empty_or_broken_string()
    {
        var empty = Assert.Throws<InvalidOperationException>(() => ConnectionStringHelper.Normalize(""));
        Assert.True(empty.Message.Contains("empty"));
        Assert.Throws<InvalidOperationException>(() => ConnectionStringHelper.Normalize("postgresql://"));
    }
}
