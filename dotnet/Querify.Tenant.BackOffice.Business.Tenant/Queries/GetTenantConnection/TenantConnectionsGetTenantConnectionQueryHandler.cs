using Querify.Common.EntityFramework.Tenant;
using Querify.Models.Tenant.Dtos.TenantConnection;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Querify.Tenant.BackOffice.Business.Tenant.Queries.GetTenantConnection;

public class TenantConnectionsGetTenantConnectionQueryHandler(TenantDbContext dbContext)
    : IRequestHandler<TenantConnectionsGetTenantConnectionQuery, TenantConnectionDto?>
{
    public Task<TenantConnectionDto?> Handle(TenantConnectionsGetTenantConnectionQuery request,
        CancellationToken cancellationToken) =>
        dbContext.TenantConnections
            .AsNoTracking()
            .Where(connection => connection.Id == request.Id)
            .Select(connection => new TenantConnectionDto
            {
                Id = connection.Id,
                Module = connection.Module,
                ConnectionString = string.Empty,
                IsCurrent = connection.IsCurrent
            })
            .SingleOrDefaultAsync(cancellationToken);
}
