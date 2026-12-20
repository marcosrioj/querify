using MediatR;

namespace Querify.Integrations.Common.Persistence.IntegrationsDb.Storage;

internal interface IIntegrationRequest;

// Load credentials only when an authenticated integration command/query actually runs.
internal sealed class IntegrationScopeBehavior<TRequest, TResponse>(IntegrationVault vault)
    : IPipelineBehavior<TRequest, TResponse> where TRequest : IIntegrationRequest
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        await vault.Open(cancellationToken);
        var result = await next(cancellationToken);
        await vault.Commit(cancellationToken);
        return result;
    }
}
