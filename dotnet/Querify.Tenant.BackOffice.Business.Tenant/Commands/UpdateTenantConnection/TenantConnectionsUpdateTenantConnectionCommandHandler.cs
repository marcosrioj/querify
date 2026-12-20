using Querify.Common.EntityFramework.Tenant;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Net;

namespace Querify.Tenant.BackOffice.Business.Tenant.Commands.UpdateTenantConnection;

public class TenantConnectionsUpdateTenantConnectionCommandHandler(TenantDbContext dbContext)
    : IRequestHandler<TenantConnectionsUpdateTenantConnectionCommand>
{
    public async Task Handle(TenantConnectionsUpdateTenantConnectionCommand request,
        CancellationToken cancellationToken)
    {
        var connection = await dbContext.TenantConnections
            .FirstOrDefaultAsync(entity => entity.Id == request.Id, cancellationToken);

        if (connection is null)
        {
            throw new ApiErrorException(
                $"Tenant connection '{request.Id}' was not found.",
                errorCode: (int)HttpStatusCode.NotFound);
        }

        connection.Module = request.Module;
        if (!string.IsNullOrWhiteSpace(request.ConnectionString))
            connection.ConnectionString = request.ConnectionString;
        connection.IsCurrent = request.IsCurrent;

        await dbContext.SaveTenantConnectionAsync(connection, cancellationToken);
    }
}
