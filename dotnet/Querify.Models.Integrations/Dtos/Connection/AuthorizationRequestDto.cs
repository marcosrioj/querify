namespace Querify.Models.Integrations.Dtos.Connection;

public sealed record AuthorizationRequestDto(string Code, string State, string? ClientId = null);
