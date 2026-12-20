using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Text;

namespace Querify.Common.EntityFramework.Tenant.Helpers;

public static class TenantHelper
{
    public static string GenerateSlug(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return string.Empty;

        var normalized = name
            .ToLowerInvariant()
            .Normalize(NormalizationForm.FormD);

        var sb = new StringBuilder();

        foreach (var c in normalized)
        {
            var category = Char.GetUnicodeCategory(c);

            if (category != UnicodeCategory.NonSpacingMark &&
                char.IsLetterOrDigit(c))
            {
                sb.Append(c);
            }
        }

        return sb.Length >= 1
            ? sb.ToString()
            : string.Empty;
    }

    public static async Task<string> GenerateUniqueSlugAsync(
        this TenantDbContext dbContext,
        string tenantName,
        Guid? tenantId,
        CancellationToken cancellationToken)
    {
        var baseSlug = GenerateSlug(tenantName);
        if (string.IsNullOrWhiteSpace(baseSlug))
        {
            baseSlug = $"tenant{Guid.NewGuid():N}";
        }

        var candidate = baseSlug;
        var counter = 2;

        while (await dbContext.Tenants
                   .AsNoTracking()
                   .AnyAsync(entity => entity.Id != tenantId && entity.Slug == candidate, cancellationToken))
        {
            candidate = $"{baseSlug}{counter}";
            counter++;
        }

        return candidate;
    }
}
