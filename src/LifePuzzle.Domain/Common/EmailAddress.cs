namespace LifePuzzle.Domain.Common;

/// <summary>
/// The single rule for comparing email addresses: trimmed and lower-cased; for Gmail, dots and any
/// "+suffix" in the local part are ignored and googlemail.com equals gmail.com, as Gmail itself treats them.
/// </summary>
public static class EmailAddress
{
    private static readonly string[] GmailDomains = ["gmail.com", "googlemail.com"];

    public static string Normalize(string email)
    {
        var normalized = email.Trim().ToLowerInvariant();
        var at = normalized.LastIndexOf('@');
        if (at <= 0)
        {
            return normalized;
        }

        var local = normalized[..at];
        var domain = normalized[(at + 1)..];
        if (!GmailDomains.Contains(domain))
        {
            return normalized;
        }

        var plus = local.IndexOf('+');
        if (plus >= 0)
        {
            local = local[..plus];
        }

        return $"{local.Replace(".", string.Empty)}@gmail.com";
    }
}
