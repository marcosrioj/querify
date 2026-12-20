using System.Text.Json;
using Querify.Integrations.Portal.Business.OpenAi.Inference;
using Querify.Models.Integrations.Dtos.OpenAi;

namespace Querify.Integrations.Portal.Business.OpenAi.ChatGpt;

// The plan catalogue decides which models this ChatGPT account can use. Keep the provider's order.
internal static class ChatGptCatalog
{
    private const int MaxModels = 1000;

    internal static OpenAiModelDto[] Parse(JsonElement root)
    {
        var entries = root.GetProperty("models");
        if (entries.ValueKind != JsonValueKind.Array || entries.GetArrayLength() > MaxModels)
        {
            throw new InvalidOperationException("Invalid catalogue.");
        }
        var models = new List<OpenAiModelDto>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var model in entries.EnumerateArray())
        {
            if (OpenAiApi.Text(model, "visibility") != "list")
            {
                continue;
            }
            var id = OpenAiApi.Text(model, "slug");
            if (id == null || !OpenAiCatalog.Slug().IsMatch(id) || !seen.Add(id))
            {
                throw new InvalidOperationException("Invalid model.");
            }
            var title = OpenAiApi.Text(model, "display_name") is { Length: > 0 and <= 120 } name ? name : id;
            models.Add(new OpenAiModelDto(id, title, Efforts(model)));
        }
        return models.ToArray();
    }

    internal static string[] Efforts(JsonElement model)
    {
        if (
            !model.TryGetProperty("supported_reasoning_levels", out var levels)
                && !model.TryGetProperty("supported_reasoning_efforts", out levels)
            || levels.ValueKind != JsonValueKind.Array
        )
        {
            return [];
        }
        var found = new HashSet<string>(StringComparer.Ordinal);
        foreach (var level in levels.EnumerateArray())
        {
            var value =
                level.ValueKind == JsonValueKind.String ? level.GetString() : OpenAiApi.Text(level, "effort");
            if (value != null && OpenAiApi.Efforts.Contains(value))
            {
                found.Add(value);
            }
        }
        return OpenAiApi.Efforts.Where(found.Contains).ToArray();
    }
}
