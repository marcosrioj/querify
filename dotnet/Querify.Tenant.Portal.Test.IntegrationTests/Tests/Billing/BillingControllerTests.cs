using Querify.Common.EntityFramework.Tenant.Providers;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Common.Infrastructure.Core.Abstractions;
using Querify.Common.Infrastructure.Core.Constants;
using Querify.Common.Infrastructure.Core.Middleware;
using Querify.Common.Infrastructure.Core.Services;
using Querify.Models.Common.Dtos;
using Querify.Models.Tenant.Dtos.Billing;
using Querify.Tenant.Portal.Business.Billing.Abstractions;
using Querify.Tenant.Portal.Business.Billing.Controllers;
using Querify.Tenant.Portal.Test.IntegrationTests.Helpers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace Querify.Tenant.Portal.Test.IntegrationTests.Tests.Billing;

public class BillingControllerTests
{
    [Fact]
    public async Task GetSummary_UsesOnlyTheValidatedHeader()
    {
        var tenantId = Guid.NewGuid();

        var (response, service) = await Invoke(tenantId, controller => controller.GetSummary(CancellationToken.None));

        var result = Assert.IsType<OkObjectResult>(response);
        var payload = Assert.IsType<TenantBillingSummaryDto>(result.Value);
        Assert.Equal(tenantId, service.SummaryTenantId);
        Assert.Equal(tenantId, payload.TenantId);
    }

    [Fact]
    public async Task GetSubscription_UsesOnlyTheValidatedHeader()
    {
        var tenantId = Guid.NewGuid();

        var (response, service) = await Invoke(tenantId, controller => controller.GetSubscription(CancellationToken.None));

        var result = Assert.IsType<OkObjectResult>(response);
        var payload = Assert.IsType<TenantSubscriptionDetailDto>(result.Value);
        Assert.Equal(tenantId, service.SubscriptionTenantId);
        Assert.Equal(tenantId, payload.TenantId);
    }

    [Fact]
    public async Task GetInvoices_UsesOnlyTheValidatedHeader()
    {
        var tenantId = Guid.NewGuid();
        var request = new BillingInvoiceGetAllRequestDto();

        var (response, service) = await Invoke(tenantId, controller => controller.GetInvoices(request, CancellationToken.None));

        var result = Assert.IsType<OkObjectResult>(response);
        _ = Assert.IsType<PagedResultDto<BillingInvoiceDto>>(result.Value);
        Assert.Equal(tenantId, service.InvoicesTenantId);
        Assert.Same(request, service.InvoicesRequest);
    }

    [Fact]
    public async Task GetPayments_UsesOnlyTheValidatedHeader()
    {
        var tenantId = Guid.NewGuid();
        var request = new BillingPaymentGetAllRequestDto();

        var (response, service) = await Invoke(tenantId, controller => controller.GetPayments(request, CancellationToken.None));

        var result = Assert.IsType<OkObjectResult>(response);
        _ = Assert.IsType<PagedResultDto<BillingPaymentDto>>(result.Value);
        Assert.Equal(tenantId, service.PaymentsTenantId);
        Assert.Same(request, service.PaymentsRequest);
    }

    [Fact]
    public async Task GetSummary_WithoutTenantHeader_ThrowsBadRequest()
    {
        var exception = await Assert.ThrowsAsync<ApiErrorException>(() =>
            Invoke(null, controller => controller.GetSummary(CancellationToken.None)));

        Assert.Equal(StatusCodes.Status400BadRequest, exception.ErrorCode);
        Assert.Equal($"Missing required header '{TenantResolutionMiddleware.TenantHeaderName}'.", exception.Message);
    }

    private static async Task<(IActionResult Response, RecordingBillingPortalService Service)> Invoke(
        Guid? tenantId, Func<BillingController, Task<IActionResult>> execute)
    {
        using var setup = TestContext.Create(tenantId: tenantId);
        var user = setup.SessionService.GetUserId();
        var http = setup.HttpContextAccessor.HttpContext!;
        http.Items[TenantContextKeys.UserIdItemKey] = user;
        http.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(new WorkspaceRequiredAttribute()), "billing"));
        if (tenantId.HasValue)
        {
            await TestDataFactory.SeedTenantAsync(setup.DbContext, id: tenantId, userId: user);
            http.Request.Headers[TenantResolutionMiddleware.TenantHeaderName] = tenantId.ToString();
        }

        var session = new SessionService(new ClaimService(setup.HttpContextAccessor), setup.HttpContextAccessor);
        var service = new RecordingBillingPortalService(session);
        IActionResult? result = null;
        var middleware = new TenantResolutionMiddleware(async context =>
        {
            // An unvalidated header change must not override the session established at the boundary.
            context.Request.Headers[TenantResolutionMiddleware.TenantHeaderName] = Guid.NewGuid().ToString();
            var controller = new BillingController(service)
            {
                ControllerContext = new ControllerContext { HttpContext = context }
            };
            result = await execute(controller);
        });
        await middleware.Invoke(http, session, new TenantMembership(setup.DbContext));
        Assert.NotNull(result);
        return (result, service);
    }

    private sealed class RecordingBillingPortalService(ISessionService session) : IBillingPortalService
    {
        public Guid SummaryTenantId { get; private set; }
        public Guid SubscriptionTenantId { get; private set; }
        public Guid InvoicesTenantId { get; private set; }
        public Guid PaymentsTenantId { get; private set; }
        public BillingInvoiceGetAllRequestDto? InvoicesRequest { get; private set; }
        public BillingPaymentGetAllRequestDto? PaymentsRequest { get; private set; }

        public Task<TenantBillingSummaryDto> GetSummary(CancellationToken cancellationToken)
        {
            SummaryTenantId = session.GetTenantId();
            return Task.FromResult(new TenantBillingSummaryDto { TenantId = SummaryTenantId });
        }

        public Task<TenantSubscriptionDetailDto> GetSubscription(CancellationToken cancellationToken)
        {
            SubscriptionTenantId = session.GetTenantId();
            return Task.FromResult(new TenantSubscriptionDetailDto { TenantId = SubscriptionTenantId });
        }

        public Task<PagedResultDto<BillingInvoiceDto>> GetInvoices(
            BillingInvoiceGetAllRequestDto requestDto,
            CancellationToken cancellationToken)
        {
            InvoicesTenantId = session.GetTenantId();
            InvoicesRequest = requestDto;
            return Task.FromResult(new PagedResultDto<BillingInvoiceDto>());
        }

        public Task<PagedResultDto<BillingPaymentDto>> GetPayments(
            BillingPaymentGetAllRequestDto requestDto,
            CancellationToken cancellationToken)
        {
            PaymentsTenantId = session.GetTenantId();
            PaymentsRequest = requestDto;
            return Task.FromResult(new PagedResultDto<BillingPaymentDto>());
        }
    }
}
