using System.Text.Json.Serialization;
using Querify.Models.Tenant.Enums;

namespace Querify.Models.Tenant.Dtos.Tenant;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class TenantPortalCreateRequestDto
{
    public required string Name { get; init; }
    public required TenantEdition Edition { get; init; }
}
