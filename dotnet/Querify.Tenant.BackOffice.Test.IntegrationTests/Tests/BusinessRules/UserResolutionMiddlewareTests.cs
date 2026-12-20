using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Querify.Common.EntityFramework.Tenant;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Common.Infrastructure.Core.Constants;
using Querify.Common.Infrastructure.Core.Services;
using Querify.Tenant.BackOffice.Test.IntegrationTests.Helpers;
using Xunit;

namespace Querify.Tenant.BackOffice.Test.IntegrationTests.Tests.BusinessRules;

public class UserResolutionMiddlewareTests
{
    [Fact]
    public async Task PortalResolvesTheSubjectAgainAfterDeletion()
    {
        using var fixture = TestContext.Create();
        var middleware = new UserResolutionMiddleware(_ => Task.CompletedTask, false);
        var first = await Resolve();
        await fixture.DbContext.Users.Where(user => user.Id == first).ExecuteDeleteAsync();
        fixture.DbContext.ChangeTracker.Clear();
        var second = await Resolve();
        Assert.NotEqual(first, second);
        Assert.NotEqual(Guid.Empty, second);

        async Task<Guid> Resolve()
        {
            var http = Request();
            await middleware.Invoke(http, new ClaimService(new HttpContextAccessor { HttpContext = http }),
                fixture.DbContext);
            return Assert.IsType<Guid>(http.Items[TenantContextKeys.UserIdItemKey]);
        }
    }

    [Fact]
    public async Task BackOfficeDoesNotProvisionOrTrustRolesFromClaims()
    {
        using var fixture = TestContext.Create();
        var middleware = new UserResolutionMiddleware(_ => Task.CompletedTask, true);
        var http = Request();
        var error = await Assert.ThrowsAsync<ApiErrorException>(() => middleware.Invoke(http,
            new ClaimService(new HttpContextAccessor { HttpContext = http }), fixture.DbContext));
        Assert.Equal(403, error.ErrorCode);
        Assert.Empty(fixture.DbContext.Users);
    }

    private static HttpContext Request()
    {
        var http = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([
                new Claim("sub", "test-subject"), new Claim("email_verified", "true"), new Claim("name", "Test"),
                new Claim("email", "user@example.test"), new Claim(ClaimTypes.Role, "Admin")
            ], "Test"))
        };
        http.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(new AuthorizeAttribute()), "Test"));
        return http;
    }
}
