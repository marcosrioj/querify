using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Common.Infrastructure.Core.Constants;
using Querify.Common.Infrastructure.Core.Middleware;
using Microsoft.AspNetCore.Http;
using Xunit;
using Querify.QnA.Public.Test.IntegrationTests.Helpers;

namespace Querify.QnA.Public.Test.IntegrationTests.Tests.Infrastructure;

public class ClientKeyResolutionMiddlewareTests
{
    [Fact]
    public async Task Invoke_ThrowsWhenHeaderIsMissing()
    {
        var middleware = new ClientKeyResolutionMiddleware(_ => Task.CompletedTask);
        var httpContext = new DefaultHttpContext();

        var exception = await Assert.ThrowsAsync<ApiErrorException>(() => middleware.Invoke(httpContext, new TestTenantClientKeyResolver(Guid.NewGuid(), "unused")));

        Assert.Equal(StatusCodes.Status400BadRequest, exception.ErrorCode);
    }

    [Fact]
    public async Task Invoke_ThrowsWhenHeaderIsEmpty()
    {
        var middleware = new ClientKeyResolutionMiddleware(_ => Task.CompletedTask);
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Headers[ClientKeyResolutionMiddleware.ClientKeyHeaderName] = "   ";

        var exception = await Assert.ThrowsAsync<ApiErrorException>(() => middleware.Invoke(httpContext, new TestTenantClientKeyResolver(Guid.NewGuid(), "unused")));

        Assert.Equal(StatusCodes.Status400BadRequest, exception.ErrorCode);
    }

    [Fact]
    public async Task Invoke_RejectsAmbiguousKeys()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers[ClientKeyResolutionMiddleware.ClientKeyHeaderName] = new[] { "one", "two" };
        var middleware = new ClientKeyResolutionMiddleware(_ => Task.CompletedTask);
        var error = await Assert.ThrowsAsync<ApiErrorException>(() =>
            middleware.Invoke(context, new TestTenantClientKeyResolver(Guid.NewGuid(), "one")));
        Assert.Equal(400, error.ErrorCode);
    }

    [Fact]
    public async Task Invoke_UsesOnlyResolvedWorkspace()
    {
        var tenantId = Guid.NewGuid();
        var context = new DefaultHttpContext();
        context.Request.Headers[ClientKeyResolutionMiddleware.ClientKeyHeaderName] = "  public-key  ";
        context.Request.Headers["X-Tenant-Id"] = Guid.NewGuid().ToString();
        var middleware = new ClientKeyResolutionMiddleware(next =>
        {
            Assert.Equal(tenantId, next.Items[TenantContextKeys.TenantIdItemKey]);
            return Task.CompletedTask;
        });
        await middleware.Invoke(context, new TestTenantClientKeyResolver(tenantId, "public-key"));
        Assert.DoesNotContain("public-key", context.Items.Values);
    }
}
