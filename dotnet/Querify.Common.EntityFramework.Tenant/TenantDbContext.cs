using Querify.Common.EntityFramework.Core;
using Querify.Common.EntityFramework.Tenant.Entities;
using Microsoft.AspNetCore.DataProtection;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Common.Infrastructure.Core.Abstractions;
using Querify.Models.Common.Enums;
using Querify.Models.User.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Microsoft.Extensions.Configuration;
using System.Net;

namespace Querify.Common.EntityFramework.Tenant;

public class TenantDbContext(
    DbContextOptions<TenantDbContext> options,
    ISessionService sessionService,
    IConfiguration configuration)
    : BaseDbContext<TenantDbContext>(options, sessionService)
{
    public DbSet<Entities.Tenant> Tenants { get; set; } = null!;
    public DbSet<BillingCustomer> BillingCustomers { get; set; } = null!;
    public DbSet<BillingInvoice> BillingInvoices { get; set; } = null!;
    public DbSet<BillingPayment> BillingPayments { get; set; } = null!;
    public DbSet<BillingProviderSubscription> BillingProviderSubscriptions { get; set; } = null!;
    public DbSet<BillingWebhookInbox> BillingWebhookInboxes { get; set; } = null!;
    public DbSet<EmailOutbox> EmailOutboxes { get; set; } = null!;
    public DbSet<TenantConnection> TenantConnections { get; set; } = null!;
    public DbSet<TenantEntitlementSnapshot> TenantEntitlementSnapshots { get; set; } = null!;
    public DbSet<TenantSubscription> TenantSubscriptions { get; set; } = null!;
    public DbSet<TenantUser> TenantUsers { get; set; } = null!;
    public DbSet<User> Users { get; set; } = null!;

    public IQueryable<TenantUser> ActiveMemberships => TenantUsers.AsNoTracking()
        .Where(m => m.Tenant.IsActive && !m.Tenant.IsDeleted && !m.User.IsDeleted);

    protected override bool IsWorkspaceDatabase => false;

    protected override IEnumerable<string> ConfigurationNamespaces =>
    [
        "Querify.Common.EntityFramework.Tenant.Configurations"
    ];


    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    private static void EnsureWorkspaceModule(ModuleEnum module)
    {
        if (module is not (ModuleEnum.QnA or ModuleEnum.Planning))
            throw new ApiErrorException("Only QnA and Planning have workspace database routes.", 400);
    }

    private static void ValidateRoute(ModuleEnum module, string connectionString)
    {
        EnsureWorkspaceModule(module);
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new ApiErrorException("A workspace database connection is required.", 400);
    }

    protected override void OnBeforeSaveChangesRules()
    {
        foreach (var entry in ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified))
        {
            switch (entry.Entity)
            {
                case Entities.Tenant tenant:
                    ValidateRoute(tenant.Module, tenant.ConnectionString);
                    break;
                case TenantConnection connection:
                    ValidateRoute(connection.Module, connection.ConnectionString);
                    break;
                case User user when entry.State == EntityState.Added || entry.Property(nameof(User.Email)).IsModified:
                    user.Email = NormalizeEmail(user.Email);
                    break;
            }
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        var provider = configuration["DataProtection:KeyRingPath"] is { Length: > 0 } path
            ? DataProtectionProvider.Create(new DirectoryInfo(path), builder => builder.SetApplicationName("Querify"))
            : DataProtectionProvider.Create("Querify");
        var protector = provider.CreateProtector("Querify.Tenant.DatabaseConnection");
        var converter = new ValueConverter<string, string>(
            value => protector.Protect(value),
            value => protector.Unprotect(value));

        modelBuilder.Entity<Entities.Tenant>()
            .Property(tenant => tenant.ConnectionString)
            .HasConversion(converter);

        modelBuilder.Entity<TenantConnection>()
            .Property(connection => connection.ConnectionString)
            .HasConversion(converter);
    }

    public async Task SaveTenantConnectionAsync(TenantConnection connection, CancellationToken token)
    {
        if (connection.IsCurrent && await TenantConnections.AnyAsync(other =>
                other.Id != connection.Id && other.Module == connection.Module && other.IsCurrent, token))
            throw new ApiErrorException($"The {connection.Module} module already has a current database.", 409);

        if (Entry(connection).State == EntityState.Detached) TenantConnections.Add(connection);
        await SaveChangesAsync(token);
    }

    public async Task<TenantConnection> GetCurrentTenantConnection(ModuleEnum module,
        CancellationToken cancellationToken = default)
    {
        EnsureWorkspaceModule(module);
        var connection = await TenantConnections
            .AsNoTracking()
            .FirstOrDefaultAsync(
                item => item.Module == module && item.IsCurrent,
                cancellationToken);

        if (connection is null)
        {
            throw new ApiErrorException(
                $"Current tenant connection for {module} was not found.",
                errorCode: (int)HttpStatusCode.NotFound);
        }

        return connection;
    }

    public string GetTenantConnectionString(Guid tenantId, ModuleEnum module)
    {
        EnsureWorkspaceModule(module);
        var route = Tenants.AsNoTracking()
            .Where(tenant => tenant.Id == tenantId && tenant.IsActive)
            .Select(tenant => new
            {
                Connection = tenant.Module == module
                    ? tenant.ConnectionString
                    : TenantConnections.Where(connection => connection.Module == module && connection.IsCurrent)
                        .Select(connection => connection.ConnectionString).SingleOrDefault()
            }).SingleOrDefault();

        if (route == null)
            throw new ApiErrorException($"Tenant '{tenantId}' was not found.", (int)HttpStatusCode.NotFound);

        var connectionString = route.Connection;
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ApiErrorException(
                $"Tenant '{tenantId}' has no active {module} connection string.",
                errorCode: (int)HttpStatusCode.InternalServerError);
        }

        return connectionString;
    }

    internal async Task<User> ResolveMemberAsync(string email, string name, CancellationToken cancellationToken)
    {
        var normalized = NormalizeEmail(email);
        // An invitation must identify one account, including addresses stored with mixed case.
        var matches = await Users.Where(u => u.Email.Trim().ToLower() == normalized)
            .Take(2).ToListAsync(cancellationToken);
        if (matches.Count > 1)
            throw new ApiErrorException("This email is linked to multiple accounts.", 409);
        if (matches.Count == 1) return matches[0];

        var user = new User
        {
            Id = Guid.NewGuid(),
            GivenName = name.Trim(),
            Email = normalized,
            Role = UserRoleType.Member
        };
        Users.Add(user);
        return user;
    }

    public async Task<Guid> EnsureUser(string externalUserId, string? userName, string? email, bool emailVerified,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(externalUserId))
            throw new ApiErrorException("An authenticated subject is required.", 401);

        var account = await Users.IgnoreQueryFilters(["SoftDelete"])
            .Where(u => u.ExternalId == externalUserId)
            .Select(u => new { u.Id, u.IsDeleted }).SingleOrDefaultAsync(cancellationToken);
        if (account?.IsDeleted == true)
            throw new ApiErrorException("The account is no longer active.", 403);
        if (account != null) return account.Id;

        if (!emailVerified || string.IsNullOrWhiteSpace(email))
            throw new ApiErrorException("A verified email is required for the first sign-in.", 403);

        var user = await ResolveMemberAsync(email, string.IsNullOrWhiteSpace(userName) ? email : userName, cancellationToken);
        if (user.ExternalId != null)
            throw new ApiErrorException("This email is already linked to another identity.", 409);

        user.ExternalId = externalUserId;
        await SaveChangesAsync(cancellationToken);
        return user.Id;
    }
}
