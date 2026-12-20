using System.Text.RegularExpressions;

namespace Querify.Common.Infrastructure.Core.Services;

public static partial class SensitiveText
{
    [GeneratedRegex(
        @"(?i)\bbearer\s+|\b[0-9a-f]{64}\b|\b(?:ya29\.|GOCSPX-|AIza[\w-]{20,}|sk-[\w-]{12,}|gh[pousr]_|github_pat_)|\b1//[a-z0-9_-]{20,}|-----BEGIN [A-Z ]*PRIVATE KEY-----|\b(refresh_token|access_token|client_secret|api[_-]?key|password)\b[""']?\s*[:=]",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Credential();

    public static bool ContainsCredential(string text) => Credential().IsMatch(text);
}
