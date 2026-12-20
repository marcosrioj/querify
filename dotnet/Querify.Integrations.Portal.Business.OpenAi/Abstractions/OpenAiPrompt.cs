using System.Text.Json.Nodes;

namespace Querify.Integrations.Portal.Business.OpenAi.Abstractions;

// Instructions are constant per feature. Input carries untrusted content for one decision.
public sealed record OpenAiPrompt(string Instructions, string Input, string SchemaName, JsonObject Schema);
