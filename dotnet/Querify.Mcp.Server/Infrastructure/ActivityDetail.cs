using Querify.Common.Infrastructure.Core.Services;

namespace Querify.Mcp.Server.Infrastructure;

public static class ActivityDetail
{
    public static bool Valid(string? detail) =>
        detail is { Length: > 0 and <= 2000 }
        && !string.IsNullOrWhiteSpace(detail)
        && !detail.Contains('\0')
        && !SensitiveText.ContainsCredential(detail);
}
