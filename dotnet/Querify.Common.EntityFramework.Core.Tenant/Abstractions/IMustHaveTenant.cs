namespace Querify.Common.EntityFramework.Core.Tenant.Abstractions;

public interface IMustHaveTenant
{
    Guid TenantId { get; }
}
