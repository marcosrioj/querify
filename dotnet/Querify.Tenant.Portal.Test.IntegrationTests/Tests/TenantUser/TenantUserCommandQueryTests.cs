using Querify.Models.Tenant.Enums;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Tenant.Portal.Business.Tenant.Commands.AddTenantMember;
using Querify.Tenant.Portal.Business.Tenant.Commands.DeleteTenantUser;
using Querify.Tenant.Portal.Business.Tenant.Queries.GetTenantUserList;
using Querify.Tenant.Portal.Business.Tenant.Service;
using Querify.Tenant.Portal.Test.IntegrationTests.Helpers;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Querify.Tenant.Portal.Test.IntegrationTests.Tests.TenantUser;

public class TenantUserCommandQueryTests
{
    [Fact]
    public async Task GetTenantUserList_ReturnsOwnerAndMembersForSelectedTenant()
    {
        var tenantId = Guid.NewGuid();
        var currentUserId = Guid.NewGuid();
        using var context = TestContext.Create(tenantId: tenantId, userId: currentUserId);

        await TestDataFactory.SeedTenantAsync(
            context.DbContext,
            id: tenantId,
            userId: currentUserId);

        var member = await TestDataFactory.SeedUserAsync(
            context.DbContext,
            email: "member@example.test");
        await TestDataFactory.SeedTenantUserAsync(
            context.DbContext,
            tenantId,
            userId: member.Id,
            role: TenantUserRoleType.Member);

        var handler = new TenantUsersGetTenantUserListQueryHandler(
            context.DbContext,
            context.SessionService,
            new TenantPortalAccessService(context.DbContext, context.SessionService));
        var result = await handler.Handle(
            new TenantUsersGetTenantUserListQuery(),
            CancellationToken.None);

        Assert.Equal(2, result.Count);
        Assert.Equal(TenantUserRoleType.Owner, result[0].Role);
        Assert.True(result[0].IsCurrentUser);
        Assert.Equal("member@example.test", result[1].Email);
        Assert.Equal(TenantUserRoleType.Member, result[1].Role);
    }

    [Fact]
    public async Task AddTenantMember_AddsExistingUserByEmail()
    {
        var tenantId = Guid.NewGuid();
        var currentUserId = Guid.NewGuid();
        using var context = TestContext.Create(tenantId: tenantId, userId: currentUserId);

        await TestDataFactory.SeedTenantAsync(
            context.DbContext,
            id: tenantId,
            userId: currentUserId);
        var user = await TestDataFactory.SeedUserAsync(
            context.DbContext,
            givenName: "Existing",
            email: "invitee@example.test");

        var handler = new TenantUsersAddTenantMemberCommandHandler(
            context.DbContext,
            new TenantPortalAccessService(context.DbContext, context.SessionService));

        var id = await handler.Handle(
            new TenantUsersAddTenantMemberCommand
            {
                Name = "Invitee",
                Email = "invitee@example.test"
            },
            CancellationToken.None);

        var tenantUser = await context.DbContext.TenantUsers.FindAsync(id);
        Assert.NotNull(tenantUser);
        Assert.Equal(tenantId, tenantUser!.TenantId);
        Assert.Equal(user.Id, tenantUser.UserId);
        Assert.Equal(TenantUserRoleType.Member, tenantUser.Role);

        var existingUser = await context.DbContext.Users.FindAsync(user.Id);
        Assert.NotNull(existingUser);
        Assert.Equal("Existing", existingUser!.GivenName);
    }

    [Fact]
    public async Task AddTenantMember_CreatesPendingMemberWithoutLogin()
    {
        var tenantId = Guid.NewGuid();
        var currentUserId = Guid.NewGuid();
        using var context = TestContext.Create(tenantId: tenantId, userId: currentUserId);

        await TestDataFactory.SeedTenantAsync(
            context.DbContext,
            id: tenantId,
            userId: currentUserId);

        var handler = new TenantUsersAddTenantMemberCommandHandler(
            context.DbContext,
            new TenantPortalAccessService(context.DbContext, context.SessionService));

        var id = await handler.Handle(
            new TenantUsersAddTenantMemberCommand
            {
                Name = "Invitee",
                Email = "invitee@example.test"
            },
            CancellationToken.None);

        var tenantUser = await context.DbContext.TenantUsers.FindAsync(id);
        Assert.NotNull(tenantUser);

        var createdUser = await context.DbContext.Users.FindAsync(tenantUser!.UserId);
        Assert.NotNull(createdUser);
        Assert.Equal("Invitee", createdUser!.GivenName);
        Assert.Equal("invitee@example.test", createdUser.Email);
        Assert.Null(createdUser.ExternalId);
    }

    [Fact]
    public async Task AddTenantMember_ThrowsWhenEmailAlreadyExistsInTenantForDifferentUser()
    {
        var tenantId = Guid.NewGuid();
        var currentUserId = Guid.NewGuid();
        using var context = TestContext.Create(tenantId: tenantId, userId: currentUserId);

        await TestDataFactory.SeedTenantAsync(
            context.DbContext,
            id: tenantId,
            userId: currentUserId);

        var existingUser = await TestDataFactory.SeedUserAsync(
            context.DbContext,
            givenName: "Before",
            email: "member@example.test",
            externalId: "registered-member");
        await TestDataFactory.SeedTenantUserAsync(
            context.DbContext,
            tenantId,
            userId: existingUser.Id,
            role: TenantUserRoleType.Member);

        var handler = new TenantUsersAddTenantMemberCommandHandler(
            context.DbContext,
            new TenantPortalAccessService(context.DbContext, context.SessionService));

        var exception = await Assert.ThrowsAsync<ApiErrorException>(() => handler.Handle(
            new TenantUsersAddTenantMemberCommand
            {
                Name = "After",
                Email = "member@example.test"
            },
            CancellationToken.None));

        Assert.Equal(400, exception.ErrorCode);

        var tenantUsers = await context.DbContext.TenantUsers
            .Include(entity => entity.User)
            .Where(entity => entity.TenantId == tenantId)
            .ToListAsync();

        Assert.Single(tenantUsers, entity => entity.User.Email == "member@example.test");

        var updatedUser = await context.DbContext.Users.FindAsync(existingUser.Id);
        Assert.NotNull(updatedUser);
        Assert.Equal("Before", updatedUser!.GivenName);
    }

    [Fact]
    public async Task AddTenantMember_RejectsOwnerAndPreservesName()
    {
        var tenantId = Guid.NewGuid();
        var currentUserId = Guid.NewGuid();
        using var context = TestContext.Create(tenantId: tenantId, userId: currentUserId);

        await TestDataFactory.SeedTenantAsync(
            context.DbContext,
            id: tenantId,
            userId: currentUserId);


        var handler = new TenantUsersAddTenantMemberCommandHandler(
            context.DbContext,
            new TenantPortalAccessService(context.DbContext, context.SessionService));

        var error = await Assert.ThrowsAsync<ApiErrorException>(() => handler.Handle(
            new TenantUsersAddTenantMemberCommand
            {
                Name = "Updated Owner",
                Email = $"{currentUserId:N}@example.test"
            },
            CancellationToken.None));

        Assert.Equal(400, error.ErrorCode);

        var currentUser = await context.DbContext.Users.FindAsync(currentUserId);
        Assert.NotNull(currentUser);
        Assert.NotEqual("Updated Owner", currentUser!.GivenName);
    }

    [Fact]
    public async Task AddTenantMember_ThrowsWhenCurrentUserIsNotOwner()
    {
        var tenantId = Guid.NewGuid();
        var ownerUserId = Guid.NewGuid();
        var currentUserId = Guid.NewGuid();
        using var context = TestContext.Create(tenantId: tenantId, userId: currentUserId);

        await TestDataFactory.SeedTenantAsync(
            context.DbContext,
            id: tenantId,
            userId: ownerUserId);
        await TestDataFactory.SeedTenantUserAsync(
            context.DbContext,
            tenantId,
            userId: currentUserId,
            role: TenantUserRoleType.Member);
        await TestDataFactory.SeedUserAsync(
            context.DbContext,
            email: "invitee@example.test");

        var handler = new TenantUsersAddTenantMemberCommandHandler(
            context.DbContext,
            new TenantPortalAccessService(context.DbContext, context.SessionService));

        var exception = await Assert.ThrowsAsync<ApiErrorException>(() => handler.Handle(
            new TenantUsersAddTenantMemberCommand
            {
                Name = "Invitee",
                Email = "invitee@example.test"
            },
            CancellationToken.None));

        Assert.Equal(403, exception.ErrorCode);
    }

    [Fact]
    public async Task DeleteTenantUser_OnlyUsesTheSessionWorkspaceEvenWhenBothAreOwned()
    {
        using var context = TestContext.Create();
        var db = context.DbContext;
        var user = context.SessionService.GetUserId();
        var first = await TestDataFactory.SeedTenantAsync(db, id: context.SessionService.GetTenantId(), userId: user);
        var second = await TestDataFactory.SeedTenantAsync(db, userId: user);
        var foreign = await TestDataFactory.SeedTenantUserAsync(db, second.Id);
        var handler = new TenantUsersDeleteTenantUserCommandHandler(db,
            new TenantPortalAccessService(db, context.SessionService));
        var error = await Assert.ThrowsAsync<ApiErrorException>(() =>
            handler.Handle(new TenantUsersDeleteTenantUserCommand { Id = foreign.Id }, default));
        Assert.Equal(404, error.ErrorCode);
        Assert.Equal($"Tenant user '{foreign.Id}' was not found.", error.Message);
        Assert.True(await db.TenantUsers.AnyAsync(m => m.TenantId == second.Id && m.Id == foreign.Id));

        var owner = first.TenantUsers.Single();
        var rejected = await Assert.ThrowsAsync<ApiErrorException>(() =>
            handler.Handle(new TenantUsersDeleteTenantUserCommand { Id = owner.Id }, default));
        Assert.Equal(400, rejected.ErrorCode);
        Assert.True(await db.TenantUsers.AnyAsync(m => m.TenantId == first.Id && m.Id == owner.Id));
    }

    [Fact]
    public async Task DeleteTenantUser_RemovesMemberButNotOwner()
    {
        var tenantId = Guid.NewGuid();
        var currentUserId = Guid.NewGuid();
        using var context = TestContext.Create(tenantId: tenantId, userId: currentUserId);

        await TestDataFactory.SeedTenantAsync(
            context.DbContext,
            id: tenantId,
            userId: currentUserId);
        var member = await TestDataFactory.SeedUserAsync(
            context.DbContext,
            email: "member@example.test");
        var memberLink = await TestDataFactory.SeedTenantUserAsync(
            context.DbContext,
            tenantId,
            userId: member.Id,
            role: TenantUserRoleType.Member);

        var handler = new TenantUsersDeleteTenantUserCommandHandler(
            context.DbContext,
            new TenantPortalAccessService(context.DbContext, context.SessionService));

        await handler.Handle(
            new TenantUsersDeleteTenantUserCommand { Id = memberLink.Id },
            CancellationToken.None);

        var visibleTenantUser = await context.DbContext.TenantUsers
            .AsNoTracking()
            .FirstOrDefaultAsync(entity => entity.Id == memberLink.Id);
        Assert.Null(visibleTenantUser);

        var deletedTenantUser = await context.DbContext.TenantUsers.IgnoreQueryFilters(["SoftDelete"])
            .AsNoTracking()
            .FirstOrDefaultAsync(entity => entity.Id == memberLink.Id);
        Assert.NotNull(deletedTenantUser);
        Assert.True(deletedTenantUser!.IsDeleted);
    }

    [Fact]
    public async Task DeleteTenantUser_ThrowsWhenCurrentUserIsNotOwner()
    {
        var tenantId = Guid.NewGuid();
        var ownerUserId = Guid.NewGuid();
        var currentUserId = Guid.NewGuid();
        using var context = TestContext.Create(tenantId: tenantId, userId: currentUserId);

        await TestDataFactory.SeedTenantAsync(
            context.DbContext,
            id: tenantId,
            userId: ownerUserId);
        await TestDataFactory.SeedTenantUserAsync(
            context.DbContext,
            tenantId,
            userId: currentUserId,
            role: TenantUserRoleType.Member);
        var member = await TestDataFactory.SeedUserAsync(
            context.DbContext,
            email: "member@example.test");
        var memberLink = await TestDataFactory.SeedTenantUserAsync(
            context.DbContext,
            tenantId,
            userId: member.Id,
            role: TenantUserRoleType.Member);

        var handler = new TenantUsersDeleteTenantUserCommandHandler(
            context.DbContext,
            new TenantPortalAccessService(context.DbContext, context.SessionService));

        var exception = await Assert.ThrowsAsync<ApiErrorException>(() => handler.Handle(
            new TenantUsersDeleteTenantUserCommand { Id = memberLink.Id },
            CancellationToken.None));

        Assert.Equal(403, exception.ErrorCode);
    }
}
