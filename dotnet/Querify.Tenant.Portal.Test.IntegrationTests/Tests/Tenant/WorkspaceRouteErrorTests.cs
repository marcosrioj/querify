using Querify.Common.EntityFramework.Tenant.Providers;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Models.Common.Enums;
using Querify.Tenant.Portal.Test.IntegrationTests.Helpers;
using Xunit;

namespace Querify.Tenant.Portal.Test.IntegrationTests.Tests.Tenant;

public class WorkspaceRouteErrorTests
{
    [Theory]
    [InlineData(false, 404, "The requested record was not found.")]
    [InlineData(true, 500, "The service is unavailable right now.")]
    public async Task RouteFailures_DoNotExposeWorkspaceIds(bool active, int status, string message)
    {
        using var context = TestContext.Create(userId: Guid.NewGuid());
        var tenant = await TestDataFactory.SeedTenantAsync(context.DbContext,
            module: ModuleEnum.QnA, isActive: active);
        var provider = new TenantConnectionStringProvider(context.DbContext);

        var error = Assert.Throws<ApiErrorException>(() => provider.GetConnectionString(tenant.Id, ModuleEnum.Planning));

        Assert.Equal(status, error.ErrorCode);
        Assert.Equal(message, error.Message);
        Assert.DoesNotContain(tenant.Id.ToString(), error.Message);
    }
}
