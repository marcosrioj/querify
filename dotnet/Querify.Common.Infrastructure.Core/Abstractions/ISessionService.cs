
namespace Querify.Common.Infrastructure.Core.Abstractions;

public interface ISessionService
{
    Guid GetTenantId();
    Guid GetUserId();
    string? GetUserName();
}
