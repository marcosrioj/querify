using System.Text.Json;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Tenant.Portal.Business.Tenant.Service;
using Querify.Tenant.Portal.Test.IntegrationTests.Helpers;
using Xunit;

namespace Querify.Tenant.Portal.Test.IntegrationTests.Tests.Tenant;

public class TenantPortalAccessTests
{
    [Fact]
    public async Task AccessChecksReturnOnlyTheAuthorizedSessionWorkspace()
    {
        using var setup = TestContext.Create();
        var selected = setup.SessionService.GetTenantId();
        var user = setup.SessionService.GetUserId();
        await TestDataFactory.SeedTenantAsync(setup.DbContext, userId: user);
        await TestDataFactory.SeedTenantAsync(setup.DbContext, id: selected, userId: user);
        var access = new TenantPortalAccessService(setup.DbContext, setup.SessionService);

        Assert.Equal(selected, await access.EnsureAccessAsync(default));
        Assert.Equal(selected, await access.EnsureOwnerAccessAsync(default));
        Assert.Equal(selected, (await access.GetOwnedTenantAsync(default)).Id);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("inactive")]
    [InlineData("deleted")]
    [InlineData("nonmember")]
    public async Task UnavailableWorkspaces_HaveIdenticalStatusAndBody(string reason)
    {
        using var setup = TestContext.Create();
        var id = setup.SessionService.GetTenantId();
        var userId = setup.SessionService.GetUserId();
        if (reason != "missing")
        {
            var tenant = await TestDataFactory.SeedTenantAsync(setup.DbContext, id: id,
                isActive: reason != "inactive", userId: reason == "nonmember" ? Guid.NewGuid() : userId);
            if (reason == "deleted")
            {
                tenant.IsDeleted = true;
                await setup.DbContext.SaveChangesAsync();
            }
        }

        var access = new TenantPortalAccessService(setup.DbContext, setup.SessionService);
        var expected = JsonSerializer.Serialize(new ApiErrorException(
            "The selected workspace is not available for the current user.", 403).GetError());

        foreach (var check in new Func<Task>[]
                 {
                     () => access.EnsureAccessAsync(default),
                     () => access.EnsureOwnerAccessAsync(default),
                     () => access.GetOwnedTenantAsync(default)
                 })
        {
            var error = await Assert.ThrowsAsync<ApiErrorException>(check);
            Assert.Equal(403, error.ErrorCode);
            Assert.Equal(expected, JsonSerializer.Serialize(error.GetError()));
        }
    }
}
