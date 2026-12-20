using Microsoft.EntityFrameworkCore;
using Querify.Common.Architecture.Test.IntegrationTests.Shared.Tenancy;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Models.Common.Enums;
using Querify.Models.User.Enums;
using Querify.Tenant.BackOffice.Test.IntegrationTests.Helpers;
using Xunit;
using Querify.Models.Tenant.Enums;
using Querify.Common.EntityFramework.Tenant.Helpers;

namespace Querify.Tenant.BackOffice.Test.IntegrationTests.Tests.BusinessRules;

public class TenantDbContextBusinessRulesTests
{
    [Fact]
    public async Task GetCurrentTenantConnection_ReturnsCurrentConnection()
    {
        using var context = TestContext.Create();
        await TestDataFactory.SeedTenantConnectionAsync(context.DbContext, module: ModuleEnum.QnA, isCurrent: false);
        var current = await TestDataFactory.SeedTenantConnectionAsync(
            context.DbContext,
            module: ModuleEnum.QnA,
            isCurrent: true);

        var result = await context.DbContext.GetCurrentTenantConnection(ModuleEnum.QnA);

        Assert.Equal(current.Id, result.Id);
        Assert.True(result.IsCurrent);
    }

    [Fact]
    public async Task GetCurrentTenantConnection_ThrowsWhenMissing()
    {
        using var context = TestContext.Create();

        var exception =
            await Assert.ThrowsAsync<ApiErrorException>(() =>
                context.DbContext.GetCurrentTenantConnection(ModuleEnum.QnA));

        Assert.Equal(404, exception.ErrorCode);
    }

    [Fact]
    public async Task GetTenantConnectionString_ReturnsWhenActive()
    {
        using var context = TestContext.Create();
        var tenant = await TestDataFactory.SeedTenantAsync(
            context.DbContext,
            connectionString: IntegrationTestConnectionStrings.QnA,
            isActive: true);

        var result = context.DbContext.GetTenantConnectionString(tenant.Id, ModuleEnum.QnA);

        Assert.Equal(tenant.ConnectionString, result);
    }

    [Fact]
    public async Task GetTenantConnectionString_ReturnsCurrentConnectionForRequestedModule()
    {
        using var context = TestContext.Create();
        var tenant = await TestDataFactory.SeedTenantAsync(
            context.DbContext,
            module: ModuleEnum.QnA,
            connectionString: IntegrationTestConnectionStrings.QnA);
        var planningConnectionString = IntegrationTestConnectionStrings.CreateNamed("querify-planning-tests");
        await TestDataFactory.SeedTenantConnectionAsync(
            context.DbContext,
            module: ModuleEnum.Planning,
            connectionString: planningConnectionString);

        var result = context.DbContext.GetTenantConnectionString(tenant.Id, ModuleEnum.Planning);

        Assert.Equal(planningConnectionString, result);
    }

    [Fact]
    public async Task GetTenantConnectionString_ThrowsWhenInactive()
    {
        using var context = TestContext.Create();
        var tenant = await TestDataFactory.SeedTenantAsync(
            context.DbContext,
            isActive: false);

        var exception =
            Assert.Throws<ApiErrorException>(() =>
                context.DbContext.GetTenantConnectionString(tenant.Id, ModuleEnum.QnA));

        Assert.Equal(404, exception.ErrorCode);
    }

    [Fact]
    public void GetTenantConnectionString_ThrowsWhenMissing()
    {
        using var context = TestContext.Create();

        var exception =
            Assert.Throws<ApiErrorException>(() =>
                context.DbContext.GetTenantConnectionString(Guid.NewGuid(), ModuleEnum.QnA));

        Assert.Equal(404, exception.ErrorCode);
    }

    [Theory]
    [InlineData(ModuleEnum.QnA)]
    [InlineData(ModuleEnum.Planning)]
    public async Task BlankRoutesCannotBeProvisioned(ModuleEnum module)
    {
        using var context = TestContext.Create();
        var db = context.DbContext;
        var primary = await Assert.ThrowsAsync<ApiErrorException>(() =>
            TestDataFactory.SeedTenantAsync(db, module: module, connectionString: " "));
        Assert.Equal(400, primary.ErrorCode);
        db.ChangeTracker.Clear();
        var current = await Assert.ThrowsAsync<ApiErrorException>(() =>
            TestDataFactory.SeedTenantConnectionAsync(db, module, connectionString: ""));
        Assert.Equal(400, current.ErrorCode);
        Assert.Empty(db.Tenants);
        Assert.Empty(db.TenantConnections);
    }

    [Theory]
    [InlineData(ModuleEnum.Tenant)]
    [InlineData(ModuleEnum.Integrations)]
    public async Task ControlPlaneModulesNeverUseWorkspaceRoutes(ModuleEnum module)
    {
        using var context = TestContext.Create();
        var db = context.DbContext;
        var tenant = await TestDataFactory.SeedTenantAsync(db);
        Assert.Equal(400, Assert.Throws<ApiErrorException>(() =>
            db.GetTenantConnectionString(tenant.Id, module)).ErrorCode);
        Assert.Equal(400, (await Assert.ThrowsAsync<ApiErrorException>(() =>
            db.GetCurrentTenantConnection(module))).ErrorCode);
    }

    [Fact]
    public async Task PlanningRequiresAnExplicitCurrentRouteForExistingQnAWorkspaces()
    {
        using var context = TestContext.Create();
        var db = context.DbContext;
        var tenant = await TestDataFactory.SeedTenantAsync(db);
        await TestDataFactory.SeedTenantConnectionAsync(db, ModuleEnum.Planning, isCurrent: false);
        Assert.Equal(500, Assert.Throws<ApiErrorException>(() =>
            db.GetTenantConnectionString(tenant.Id, ModuleEnum.Planning)).ErrorCode);

        var route = await TestDataFactory.SeedTenantConnectionAsync(db, ModuleEnum.Planning,
            IntegrationTestConnectionStrings.CreateNamed("planning"));
        Assert.Equal(route.ConnectionString, db.GetTenantConnectionString(tenant.Id, ModuleEnum.Planning));
        db.TenantConnections.Remove(route);
        await db.SaveChangesAsync();
        Assert.Equal(500, Assert.Throws<ApiErrorException>(() =>
            db.GetTenantConnectionString(tenant.Id, ModuleEnum.Planning)).ErrorCode);
        Assert.Equal(tenant.ConnectionString, db.GetTenantConnectionString(tenant.Id, ModuleEnum.QnA));
    }

    [Fact]
    public async Task InvitationFindsExistingAccountWithoutTransferringItsRoleFromAnotherWorkspace()
    {
        using var context = TestContext.Create();
        var db = context.DbContext;
        var user = await TestDataFactory.SeedUserAsync(db, email: " Person@Example.test ");
        Assert.Equal("person@example.test", user.Email);
        var first = await TestDataFactory.SeedTenantAsync(db, userId: user.Id);
        var second = await TestDataFactory.SeedTenantAsync(db);
        await db.Users.Where(u => u.Id == user.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(u => u.Email, "Person@Example.test"));
        db.ChangeTracker.Clear();

        await db.AddMembershipAsync(second.Id, " person@example.test ", "Other name", TenantUserRoleType.Member, default);
        var roles = await db.ActiveMemberships.Where(m => m.UserId == user.Id)
            .ToDictionaryAsync(m => m.TenantId, m => m.Role);
        Assert.Equal(TenantUserRoleType.Owner, roles[first.Id]);
        Assert.Equal(TenantUserRoleType.Member, roles[second.Id]);
        Assert.Equal(2, await db.Users.CountAsync());
        Assert.Equal(user.GivenName, (await db.Users.SingleAsync(u => u.Id == user.Id)).GivenName);
    }

    [Fact]
    public async Task AmbiguousAddressCannotGrantMembershipOrBindAnIdentity()
    {
        using var context = TestContext.Create();
        var db = context.DbContext;
        var tenant = await TestDataFactory.SeedTenantAsync(db);
        await TestDataFactory.SeedUserAsync(db, email: "member@example.test");
        var other = await TestDataFactory.SeedUserAsync(db);
        await db.Users.Where(u => u.Id == other.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(u => u.Email, "MEMBER@example.test"));
        db.ChangeTracker.Clear();

        Assert.Equal(409, (await Assert.ThrowsAsync<ApiErrorException>(() =>
            db.AddMembershipAsync(tenant.Id, "member@example.test", "Test", TenantUserRoleType.Member, default))).ErrorCode);
        Assert.Equal(409, (await Assert.ThrowsAsync<ApiErrorException>(() =>
            db.EnsureUser("new-subject", "Test", "member@example.test", true))).ErrorCode);
        Assert.Single(await db.ActiveMemberships.ToListAsync());
        Assert.False(await db.Users.AnyAsync(u => u.ExternalId == "new-subject"));
    }

    [Fact]
    public async Task PendingMemberCanOnlyBeBoundToOneVerifiedIdentity()
    {
        using var context = TestContext.Create();
        var db = context.DbContext;
        const string email = "member@example.test";
        var tenant = await TestDataFactory.SeedTenantAsync(db);
        await db.AddMembershipAsync(tenant.Id, " MEMBER@example.test ", "Member", TenantUserRoleType.Member, default);
        var invited = db.Users.Single(u => u.Email == email);
        Assert.Null(invited.ExternalId);
        var forbidden = await Assert.ThrowsAsync<ApiErrorException>(() => db.EnsureUser("first", "Test", email, false));
        Assert.Equal(403, forbidden.ErrorCode);
        Assert.Equal(invited.Id, await db.EnsureUser("first", "Test", email, true));
        Assert.Equal(invited.Id, await db.EnsureUser("first", null, null, false));
        var conflict = await Assert.ThrowsAsync<ApiErrorException>(() => db.EnsureUser("second", "Test", email, true));
        Assert.Equal(409, conflict.ErrorCode);
        Assert.Single(db.Users.Where(u => u.Email == email));
    }

    [Fact]
    public async Task EnsureUser_ReturnsExistingUserId()
    {
        using var context = TestContext.Create();
        var user = await TestDataFactory.SeedUserAsync(
            context.DbContext,
            givenName: "Pat",
            email: "pat@example.test",
            externalId: "ext-pat",
            role: UserRoleType.Member);

        var result = await context.DbContext.EnsureUser("ext-pat", "Pat", "pat@example.test", true);

        Assert.Equal(user.Id, result);
    }

    [Fact]
    public async Task EnsureUser_CreatesUserWhenMissing()
    {
        using var context = TestContext.Create();

        var result = await context.DbContext.EnsureUser("ext-new", "New", "new@example.test", true);

        var user = await context.DbContext.Users.FindAsync(result);
        Assert.NotNull(user);
        Assert.Equal("New", user!.GivenName);
        Assert.Equal("ext-new", user.ExternalId);
        Assert.Equal("new@example.test", user.Email);
        Assert.Equal(UserRoleType.Member, user.Role);
    }

    [Fact]
    public async Task EnsureUser_ThrowsWhenMissingFields()
    {
        using var context = TestContext.Create();

        var exception =
            await Assert.ThrowsAsync<ApiErrorException>(() =>
                context.DbContext.EnsureUser("", "Name", "mail@example.test", true));

        Assert.Equal(401, exception.ErrorCode);
    }
}
