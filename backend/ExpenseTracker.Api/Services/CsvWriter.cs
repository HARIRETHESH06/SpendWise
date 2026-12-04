using System.Globalization;
using System.Text;
using ExpenseTracker.Api.Models;

namespace ExpenseTracker.Api.Services;

public static class CsvWriter
{
    public static string Build(IEnumerable<Expense> expenses)
    {
        var sb = new StringBuilder();
        sb.Append("Date,Description,Category,Amount\r\n");
        foreach (var e in expenses)
        {
            sb.Append(e.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(',')
              .Append(Cell(e.Description)).Append(',')
              .Append(Cell(e.Category)).Append(',')
              .Append(e.Amount.ToString("0.00", CultureInfo.InvariantCulture))
              .Append("\r\n");
        }
        return sb.ToString();
    }

    /// <summary>
    /// Quotes a text cell. Cells that start with = + - @ are prefixed with an apostrophe, because Excel would
    /// otherwise run them as a formula ("CSV injection"), and the description is typed by the user.
    /// </summary>
    public static string Cell(string? value)
    {
        var text = value ?? "";
        if (text.Length > 0 && "=+-@\t\r".Contains(text[0])) text = "'" + text;
        return "\"" + text.Replace("\"", "\"\"") + "\"";
    }
}
