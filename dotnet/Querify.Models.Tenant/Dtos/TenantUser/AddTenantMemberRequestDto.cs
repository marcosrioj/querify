using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Querify.Models.Tenant.Dtos.TenantUser;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class AddTenantMemberRequestDto
{
    public required Guid TenantId { get; init; }
    [Required, MaxLength(100)] public required string Name { get; init; }
    [Required, EmailAddress, MaxLength(200)] public required string Email { get; init; }
}
