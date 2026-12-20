using System.Text.Json;
using System.Text.Json.Serialization;

namespace Querify.Mcp.Common.Serialization;

public static class McpToolResultSerializer
{
    public static readonly JsonSerializerOptions JsonSerializerOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNameCaseInsensitive = false,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        MaxDepth = 12
    };

    static McpToolResultSerializer()
    {
        JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        JsonSerializerOptions.MakeReadOnly(populateMissingResolver: true);
    }

    public static string Serialize(object? value)
    {
        return JsonSerializer.Serialize(value, JsonSerializerOptions);
    }
}
