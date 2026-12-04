using System.Text;

namespace ExpenseTracker.Api.Services;

/// <summary>
/// Neon shows its connection string as a URL (postgresql://user:password@host/db?sslmode=require),
/// but the Npgsql driver wants "Host=...;Database=...;Username=...;Password=..." instead.
/// This lets you paste either form into appsettings, so a copy-paste from the Neon dashboard just works.
/// </summary>
public static class ConnectionStringHelper
{
    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException(
                "The database connection string is empty. Paste your Neon connection string into " +
                "ConnectionStrings:Default (see README, step 'Connect the database').");

        var text = value.Trim();
        var isUrl = text.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase) ||
                    text.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase);
        if (!isUrl) return text; // already in "Host=...;" form

        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || string.IsNullOrEmpty(uri.Host))
            throw new InvalidOperationException("The database connection string is not a valid PostgreSQL URL.");

        var userInfo = uri.UserInfo.Split(':', 2);
        var user = Uri.UnescapeDataString(userInfo[0]);
        var password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : "";
        var database = Uri.UnescapeDataString(uri.AbsolutePath.Trim('/'));
        var port = uri.Port > 0 ? uri.Port : 5432;

        var sb = new StringBuilder();
        sb.Append($"Host={uri.Host};Port={port};Database={database};Username={user};Password={Escape(password)}");

        // Cloud databases (Neon) require an encrypted connection. Local ones usually don't.
        var local = uri.Host is "localhost" or "127.0.0.1";
        if (!local) sb.Append(";SSL Mode=Require");

        return sb.ToString();
    }

    // A password containing ';' or quotes must be wrapped in quotes in a key=value connection string.
    private static string Escape(string password) =>
        password.IndexOfAny([';', '"', '\'', '=']) >= 0 ? "\"" + password.Replace("\"", "\"\"") + "\"" : password;
}
