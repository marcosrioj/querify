using Querify.Common.EntityFramework.Tenant.Entities;

namespace Querify.Tenant.Worker.Business.Email.Abstractions;

public interface ISystemEmailTransport
{
    Task SendAsync(EmailOutbox message, CancellationToken token);
}
