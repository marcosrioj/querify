using Querify.Common.Infrastructure.ApiErrorHandling.Exception;

namespace Querify.QnA.Common.Domain.BusinessRules.Text;

public static class TextEditRules
{
    public const string InvalidText = "Check the text field and length.";

    public static string Replace(string? current, string original, string text, int limit)
    {
        if (original is null || text is null || text.Length > limit || text.Contains('\0'))
            throw new ApiErrorException(InvalidText, 422);
        if (!string.Equals(current, original, StringComparison.Ordinal))
            throw new ApiErrorException("This record changed. Refresh and try again.", 409);

        return text;
    }
}
