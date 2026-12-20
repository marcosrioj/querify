using System.ComponentModel;
using MediatR;
using ModelContextProtocol.Server;
using Querify.Mcp.Common.Constants;
using Querify.Mcp.Server.Infrastructure;
using Querify.Tenant.Portal.Business.Billing.Abstractions;
using Querify.Tenant.Portal.Business.Tenant.Queries.GetAllTenants;
using Querify.Tenant.Portal.Business.Tenant.Queries.GetClientKey;
using Querify.Tenant.Portal.Business.Tenant.Queries.GetTenantUserList;
using Querify.Tenant.Portal.Business.User.Queries.GetUserProfile;

namespace Querify.Mcp.Server.Tools;

[McpServerToolType]
public sealed class TenantTools(
    IMediator mediator,
    IBillingPortalService billing,
    McpRequestContext requestContext)
{
    [McpServerTool(
        Name = McpToolNames.TenantListWorkspaces,
        ReadOnly = true,
        Destructive = false,
        OpenWorld = false)]
    [Description("Reads workspaces available to the authenticated user through the Tenant query boundary.")]
    public Task<string> ListWorkspaces(
        [Description(McpInvocation.DetailHint)] string? detail = null,
        CancellationToken cancellationToken = default)
    {
        return McpToolExecution.ExecuteAsync(async () =>
            await mediator.Send(new TenantsGetAllTenantsQuery(), cancellationToken));
    }

    [McpServerTool(
        Name = McpToolNames.TenantGetClientKey,
        ReadOnly = true,
        Destructive = false,
        OpenWorld = false)]
    [Description("Reads a workspace client key through the Tenant query boundary. This tool never generates or rotates keys.")]
    public Task<string> GetClientKey(
        [Description(McpInvocation.DetailHint)] string? detail = null,
        CancellationToken cancellationToken = default)
    {
        return McpToolExecution.ExecuteAsync(async () =>
            await mediator.Send(new TenantsGetClientKeyQuery { TenantId = requestContext.Session.TenantId }, cancellationToken));
    }

    [McpServerTool(
        Name = McpToolNames.TenantListMembers,
        ReadOnly = true,
        Destructive = false,
        OpenWorld = false)]
    [Description("Reads workspace members through the Tenant query boundary.")]
    public Task<string> ListMembers(
        [Description(McpInvocation.DetailHint)] string? detail = null,
        CancellationToken cancellationToken = default)
    {
        return McpToolExecution.ExecuteAsync(async () =>
            await mediator.Send(new TenantUsersGetTenantUserListQuery { TenantId = requestContext.Session.TenantId }, cancellationToken));
    }

    [McpServerTool(
        Name = McpToolNames.TenantGetProfile,
        ReadOnly = true,
        Destructive = false,
        OpenWorld = false)]
    [Description("Reads the authenticated user's profile through the Tenant User query boundary.")]
    public Task<string> GetProfile(
        [Description(McpInvocation.DetailHint)] string? detail = null,
        CancellationToken cancellationToken = default)
    {
        return McpToolExecution.ExecuteAsync(async () =>
            await mediator.Send(new UsersGetUserProfileQuery(), cancellationToken));
    }

    [McpServerTool(
        Name = McpToolNames.TenantGetBillingSummary,
        ReadOnly = true,
        Destructive = false,
        OpenWorld = false)]
    [Description("Reads workspace billing summary through the Tenant Billing query boundary.")]
    public Task<string> GetBillingSummary(
        [Description(McpInvocation.DetailHint)] string? detail = null,
        CancellationToken cancellationToken = default)
    {
        return McpToolExecution.ExecuteAsync(async () =>
            await billing.GetSummary(requestContext.Session.TenantId, cancellationToken));
    }

    [McpServerTool(
        Name = McpToolNames.TenantGetSubscription,
        ReadOnly = true,
        Destructive = false,
        OpenWorld = false)]
    [Description("Reads workspace subscription details through the Tenant Billing query boundary.")]
    public Task<string> GetSubscription(
        [Description(McpInvocation.DetailHint)] string? detail = null,
        CancellationToken cancellationToken = default)
    {
        return McpToolExecution.ExecuteAsync(async () =>
            await billing.GetSubscription(requestContext.Session.TenantId, cancellationToken));
    }

}
