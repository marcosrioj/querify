using System.Security.Cryptography;
using System.Text.Json;

namespace Querify.QnA.Portal.Business.Question.Guidance;

internal static class GuidanceRevision
{
    // Tag links and answers can change independently of the question in the Portal.
    public static string Version(Guid id, DateTime? updatedUtc, DateTime? answerUtc, IEnumerable<string> tags) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            id, question = updatedUtc?.Ticks, answer = answerUtc?.Ticks, tags = tags.Order(StringComparer.Ordinal)
        })))[..24];
}
