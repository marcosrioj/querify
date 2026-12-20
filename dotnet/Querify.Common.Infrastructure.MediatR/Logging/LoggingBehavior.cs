using System.Diagnostics;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Querify.Common.Infrastructure.MediatR.Logging;

public sealed class LoggingBehavior<TRequest, TResponse>(ILogger<LoggingBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse> where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        // Payloads and provider exceptions can contain credentials, mail and private calendar entries.
        var start = Stopwatch.GetTimestamp();
        var succeeded = false;
        try
        {
            var response = await next(cancellationToken);
            succeeded = true;
            return response;
        }
        finally
        {
            logger.Log(succeeded ? LogLevel.Debug : LogLevel.Warning,
                "Handled {Request} in {ElapsedMilliseconds} ms. Succeeded {Succeeded}",
                typeof(TRequest).Name, Stopwatch.GetElapsedTime(start).TotalMilliseconds, succeeded);
        }
    }
}
