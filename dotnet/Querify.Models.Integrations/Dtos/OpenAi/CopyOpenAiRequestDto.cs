namespace Querify.Models.Integrations.Dtos.OpenAi;

public sealed record CopyOpenAiRequestDto(Guid SourceTenantId, string Provider);
