using System.Text.Json;
using Querify.Models.Tenant.Dtos.Tenant;
using Querify.Models.Tenant.Dtos.TenantUser;
using Querify.Models.Tenant.Enums;
using Xunit;

namespace Querify.Tenant.Portal.Test.IntegrationTests.Tests.Tenant;

public class WorkspaceWriteContractTests
{
    [Theory]
    [InlineData(typeof(TenantPortalCreateRequestDto))]
    [InlineData(typeof(TenantPortalUpdateRequestDto))]
    [InlineData(typeof(AddTenantMemberRequestDto))]
    public void WriteBodiesRejectCallerSelectedWorkspaces(Type requestType)
    {
        var body = new Dictionary<string, object> { ["name"] = "Workspace" };
        if (requestType == typeof(AddTenantMemberRequestDto))
            body["email"] = "member@example.test";
        else
            body["edition"] = TenantEdition.Free;

        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        Assert.NotNull(JsonSerializer.Deserialize(JsonSerializer.Serialize(body), requestType, options));
        body["tenantId"] = Guid.NewGuid();
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize(JsonSerializer.Serialize(body), requestType, options));
    }
}
