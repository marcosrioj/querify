using Querify.Common.Architecture.Test.IntegrationTests.Shared.Tenancy;
using Querify.Common.EntityFramework.Tenant.Providers;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Models.Common.Enums;
using Querify.Models.Tenant.Enums;
using Querify.Tenant.Portal.Business.Tenant.Commands.CreateOrUpdateTenants;
using Querify.Tenant.Portal.Business.Tenant.Commands.GenerateNewClientKey;
using Querify.Tenant.Portal.Business.Tenant.Queries.GetAllTenants;
using Querify.Tenant.Portal.Business.Tenant.Queries.GetClientKey;
using Querify.Tenant.Portal.Business.Tenant.Service;
using Querify.Tenant.Portal.Test.IntegrationTests.Helpers;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Querify.Tenant.Portal.Test.IntegrationTests.Tests.Tenant;

public class TenantCommandQueryTests
{
    [Fact]
    public async Task GetAllTenants_ReturnsOnlyActiveTenantsForCurrentUser()
    {
        var currentUserId = Guid.NewGuid();
        using var context = TestContext.Create(userId: currentUserId);

        await TestDataFactory.SeedTenantAsync(
            context.DbContext,
            name: "Current User Tenant",
            module: ModuleEnum.QnA,
            isActive: true,
            userId: currentUserId);

        await TestDataFactory.SeedTenantAsync(
            context.DbContext,
            name: "Other User Tenant",
            module: ModuleEnum.QnA,
            isActive: true,
            userId: Guid.NewGuid());

        var handler = new TenantsGetAllTenantsQueryHandler(context.DbContext, context.SessionService);
        var result = await handler.Handle(new TenantsGetAllTenantsQuery(), CancellationToken.None);

        Assert.Single(result);
        Assert.Equal("Current User Tenant", result[0].Name);
        Assert.True(result[0].IsActive);
        Assert.Equal(TenantUserRoleType.Owner, result[0].CurrentUserRole);
    }

    [Fact]
    public async Task CreateOrUpdateTenants_CreatesTenantUsingCurrentConnection()
    {
        var currentUserId = Guid.NewGuid();
        using var context = TestContext.Create(userId: currentUserId);

        await TestDataFactory.SeedUserAsync(context.DbContext, id: currentUserId);
        await TestDataFactory.SeedTenantConnectionAsync(
            context.DbContext,
            module: ModuleEnum.QnA,
            connectionString: IntegrationTestConnectionStrings.QnA,
            isCurrent: true);
        await TestDataFactory.SeedTenantConnectionAsync(
            context.DbContext,
            module: ModuleEnum.Planning,
            connectionString: IntegrationTestConnectionStrings.CreateNamed("planning"),
            isCurrent: true);

        var handler = new TenantsCreateOrUpdateTenantsCommandHandler(
            context.DbContext,
            context.SessionService,
            new TenantPortalAccessService(context.DbContext, context.SessionService));
        var request = new TenantsCreateOrUpdateTenantsCommand
        {
            Name = "Portal Tenant",
            Edition = TenantEdition.Free
        };

        var result = await handler.Handle(request, CancellationToken.None);

        Assert.True(result);
        var tenants = await context.DbContext.Tenants
            .Include(item => item.TenantUsers)
            .Where(item =>
                item.TenantUsers.Any(tenantUser =>
                    tenantUser.UserId == currentUserId &&
                    tenantUser.Role == TenantUserRoleType.Owner))
            .ToListAsync();
        var tenant = Assert.Single(tenants);
        Assert.Equal("Portal Tenant", tenant.Name);
        Assert.Equal(TenantEdition.Free, tenant.Edition);
        Assert.Equal(ModuleEnum.QnA, tenant.Module);
        Assert.Equal(IntegrationTestConnectionStrings.QnA, tenant.ConnectionString);
        Assert.True(tenant.IsActive);
        Assert.Equal("portaltenant", tenant.Slug);
        var routes = new TenantConnectionStringProvider(context.DbContext);
        Assert.Equal(IntegrationTestConnectionStrings.CreateNamed("planning"),
            routes.GetConnectionString(tenant.Id, ModuleEnum.Planning));
        Assert.Equal(tenant.ConnectionString, routes.GetConnectionString(tenant.Id, ModuleEnum.QnA));
        var membership = new TenantMembership(context.DbContext);
        Assert.True(await membership.IsMember(tenant.Id, currentUserId, default));
        Assert.False(await membership.IsMember(tenant.Id, Guid.NewGuid(), default));
    }

    [Fact]
    public async Task CreateOrUpdateTenants_UpdatesExistingActiveTenant()
    {
        var currentUserId = Guid.NewGuid();
        var selectedTenantId = Guid.NewGuid();
        using var context = TestContext.Create(
            userId: currentUserId,
            tenantId: selectedTenantId);

        await TestDataFactory.SeedTenantConnectionAsync(
            context.DbContext,
            module: ModuleEnum.QnA,
            connectionString: IntegrationTestConnectionStrings.CreateNamed("newdb"),
            isCurrent: true);

        var existing = await TestDataFactory.SeedTenantAsync(
            context.DbContext,
            id: selectedTenantId,
            slug: "old-slug",
            name: "Old Name",
            edition: TenantEdition.Free,
            module: ModuleEnum.QnA,
            connectionString: IntegrationTestConnectionStrings.CreateNamed("olddb"),
            isActive: true,
            userId: currentUserId);

        var handler = new TenantsCreateOrUpdateTenantsCommandHandler(
            context.DbContext,
            context.SessionService,
            new TenantPortalAccessService(context.DbContext, context.SessionService));
        var request = new TenantsCreateOrUpdateTenantsCommand
        {
            TenantId = selectedTenantId,
            Name = "New Name",
            Edition = TenantEdition.Enterprise
        };

        var result = await handler.Handle(request, CancellationToken.None);

        Assert.True(result);
        var updated = await context.DbContext.Tenants.FindAsync(existing.Id);
        Assert.NotNull(updated);
        Assert.Equal(existing.Id, updated!.Id);
        Assert.Equal("newname", updated.Slug);
        Assert.Equal("New Name", updated.Name);
        Assert.Equal(TenantEdition.Enterprise, updated.Edition);
        Assert.Equal(IntegrationTestConnectionStrings.CreateNamed("olddb"), updated.ConnectionString);
        Assert.True(updated.IsActive);
    }

    [Fact]
    public async Task CreateOrUpdateTenants_RejectsCreateWithoutCurrentQnAConnection()
    {
        var currentUserId = Guid.NewGuid();
        using var context = TestContext.Create(userId: currentUserId);

        await TestDataFactory.SeedTenantConnectionAsync(
            context.DbContext,
            module: ModuleEnum.QnA,
            connectionString: IntegrationTestConnectionStrings.CreateNamed("old"),
            isCurrent: false);

        var handler = new TenantsCreateOrUpdateTenantsCommandHandler(
            context.DbContext,
            context.SessionService,
            new TenantPortalAccessService(context.DbContext, context.SessionService));
        var request = new TenantsCreateOrUpdateTenantsCommand
        {
            Name = "Should Skip",
            Edition = TenantEdition.Free
        };

        var exception = await Assert.ThrowsAsync<ApiErrorException>(() =>
            handler.Handle(request, CancellationToken.None));

        Assert.Equal(404, exception.ErrorCode);
        var tenantCount = await context.DbContext.TenantUsers.CountAsync(item => item.UserId == currentUserId);
        Assert.Equal(0, tenantCount);
    }

    [Fact]
    public async Task GetAllTenants_ExcludesInactiveTenantsForCurrentUser()
    {
        var currentUserId = Guid.NewGuid();
        using var context = TestContext.Create(userId: currentUserId);

        await TestDataFactory.SeedTenantAsync(
            context.DbContext,
            name: "Inactive Current User Tenant",
            module: ModuleEnum.QnA,
            isActive: false,
            userId: currentUserId);

        await TestDataFactory.SeedTenantAsync(
            context.DbContext,
            name: "Active Other User Tenant",
            module: ModuleEnum.QnA,
            isActive: true,
            userId: Guid.NewGuid());

        var handler = new TenantsGetAllTenantsQueryHandler(context.DbContext, context.SessionService);
        var result = await handler.Handle(new TenantsGetAllTenantsQuery(), CancellationToken.None);

        Assert.Empty(result);
    }

    [Fact]
    public async Task CreateOrUpdateTenants_CreatesNewTenantWhenInactiveTenantAlreadyExistsForCurrentUser()
    {
        var currentUserId = Guid.NewGuid();
        using var context = TestContext.Create(userId: currentUserId);

        await TestDataFactory.SeedTenantConnectionAsync(
            context.DbContext,
            module: ModuleEnum.QnA,
            connectionString: IntegrationTestConnectionStrings.QnA,
            isCurrent: true);

        await TestDataFactory.SeedTenantAsync(
            context.DbContext,
            slug: "willconflict",
            name: "Will Conflict",
            module: ModuleEnum.QnA,
            isActive: false,
            userId: currentUserId);

        var handler = new TenantsCreateOrUpdateTenantsCommandHandler(
            context.DbContext,
            context.SessionService,
            new TenantPortalAccessService(context.DbContext, context.SessionService));

        var result = await handler.Handle(
            new TenantsCreateOrUpdateTenantsCommand
            {
                Name = "Will Conflict",
                Edition = TenantEdition.Free
            },
            CancellationToken.None);

        Assert.True(result);
        var tenants = await context.DbContext.Tenants
            .Include(item => item.TenantUsers)
            .Where(item => item.TenantUsers.Any(tenantUser => tenantUser.UserId == currentUserId))
            .OrderBy(item => item.IsActive ? 0 : 1)
            .ThenBy(item => item.Name)
            .ToListAsync();
        Assert.Equal(2, tenants.Count);
        Assert.Contains(tenants, item => !item.IsActive && item.Slug == "willconflict");
        Assert.Contains(tenants, item => item.IsActive && item.Slug == "willconflict2");
    }

    [Fact]
    public async Task GetClientKey_ReturnsStoredClientKey()
    {
        var currentUserId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        using var context = TestContext.Create(userId: currentUserId, tenantId: tenantId);

        await TestDataFactory.SeedTenantAsync(
            context.DbContext,
            id: tenantId,
            module: ModuleEnum.QnA,
            isActive: true,
            userId: currentUserId,
            clientKey: "my-client-key");

        var handler = new TenantsGetClientKeyQueryHandler(
            context.DbContext,
            new TenantPortalAccessService(context.DbContext, context.SessionService));
        var result = await handler.Handle(new TenantsGetClientKeyQuery { TenantId = tenantId }, CancellationToken.None);

        Assert.Equal("my-client-key", result);
    }

    [Fact]
    public async Task GenerateNewClientKey_UpdatesTenantWithNewValue()
    {
        var currentUserId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        using var context = TestContext.Create(userId: currentUserId, tenantId: tenantId);

        var tenant = await TestDataFactory.SeedTenantAsync(
            context.DbContext,
            id: tenantId,
            module: ModuleEnum.QnA,
            isActive: true,
            userId: currentUserId);

        var handler = new TenantsGenerateNewClientKeyCommandHandler(
            context.DbContext,
            new TenantPortalAccessService(context.DbContext, context.SessionService));
        var generatedKey = await handler.Handle(
            new TenantsGenerateNewClientKeyCommand { TenantId = tenantId },
            CancellationToken.None);

        Assert.False(string.IsNullOrWhiteSpace(generatedKey));
        Assert.True(generatedKey.Length >= 40);

        var updatedTenant = await context.DbContext.Tenants.FindAsync(tenant.Id);
        Assert.NotNull(updatedTenant);
        Assert.Equal(generatedKey, updatedTenant!.ClientKey);
    }

    [Fact]
    public async Task RevokedMemberImmediatelyLosesAccessAndNotifications()
    {
        var userId = Guid.NewGuid();
        using var context = TestContext.Create(userId: userId);
        var tenant = await TestDataFactory.SeedTenantAsync(context.DbContext, userId: userId);
        var membership = new TenantMembership(context.DbContext);
        Assert.True(await membership.IsMember(tenant.Id, userId, default));
        Assert.Contains(userId, await membership.GetMemberIds(tenant.Id, default));
        tenant.IsActive = false;
        await context.DbContext.SaveChangesAsync();
        Assert.False(await membership.IsMember(tenant.Id, userId, default));
        Assert.Empty(await membership.GetMemberIds(tenant.Id, default));
    }
}
