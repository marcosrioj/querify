using Querify.Common.EntityFramework.Tenant.Entities;
using Querify.Models.Tenant.Enums;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Microsoft.EntityFrameworkCore;

namespace Querify.Common.EntityFramework.Tenant.Helpers;

public static class TenantUserHelper
{
    public static async Task EnsureOwnerExistsAsync(this TenantDbContext db, Guid ownerUserId, CancellationToken token)
    {
        if (!await db.Users.AnyAsync(user => user.Id == ownerUserId, token))
            throw new ApiErrorException($"Owner user '{ownerUserId}' was not found.", 404);
    }

    public static async Task<Guid> AddMembershipAsync(this TenantDbContext db, Guid tenantId,
        string email, string name, TenantUserRoleType role, CancellationToken token)
    {
        if (!Enum.IsDefined(role))
            throw new ApiErrorException("Invalid member role.", 400);

        var user = await db.ResolveMemberAsync(email, name, token);
        if (await db.TenantUsers.AnyAsync(m => m.TenantId == tenantId && m.UserId == user.Id, token))
            throw new ApiErrorException("This email is already a member of the workspace.", 400);

        var member = new TenantUser { TenantId = tenantId, UserId = user.Id, Role = role };
        if (role == TenantUserRoleType.Owner)
        {
            var members = await db.TenantUsers.Where(m => m.TenantId == tenantId).ToListAsync(token);
            members.Add(member);
            SetOwner(members, tenantId, member.UserId);
        }

        db.TenantUsers.Add(member);
        await db.SaveChangesAsync(token);
        return member.Id;
    }

    public static async Task RemoveMembershipAsync(this TenantDbContext db, Guid tenantId,
        Guid id, CancellationToken token)
    {
        var membership = await db.TenantUsers.SingleOrDefaultAsync(m => m.TenantId == tenantId && m.Id == id, token);
        if (membership == null)
            throw new ApiErrorException($"Tenant user '{id}' was not found.", 404);
        if (membership.Role == TenantUserRoleType.Owner)
            throw new ApiErrorException("The workspace owner cannot be removed.", 400);

        db.TenantUsers.Remove(membership);
        await db.SaveChangesAsync(token);
    }

    public static void SetOwner(ICollection<TenantUser> tenantUsers, Guid tenantId, Guid ownerUserId)
    {
        TenantUser? ownerMembership = null;

        foreach (var tenantUser in tenantUsers.Where(tenantUser => !tenantUser.IsDeleted))
        {
            if (tenantUser.UserId == ownerUserId)
            {
                tenantUser.Role = TenantUserRoleType.Owner;
                ownerMembership = tenantUser;
                continue;
            }

            if (tenantUser.Role == TenantUserRoleType.Owner)
            {
                tenantUser.Role = TenantUserRoleType.Member;
            }
        }

        if (ownerMembership is not null)
        {
            return;
        }

        tenantUsers.Add(new TenantUser
        {
            TenantId = tenantId,
            UserId = ownerUserId,
            Role = TenantUserRoleType.Owner
        });
    }
}
