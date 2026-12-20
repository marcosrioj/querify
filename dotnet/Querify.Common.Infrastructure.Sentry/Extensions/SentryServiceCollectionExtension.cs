using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Sentry;
using Sentry.Extensibility;
using Sentry.Protocol;

namespace Querify.Common.Infrastructure.Sentry.Extensions;

public static class SentryServiceCollectionExtension
{
    public static void AddConfiguredSentry(this WebApplicationBuilder builder)
    {
        var dsn = builder.Configuration["Sentry:Dsn"];
        if (!builder.Environment.IsProduction() || string.IsNullOrWhiteSpace(dsn)) return;

        builder.WebHost.UseSentry((_, options) =>
        {
            options.Dsn = dsn;
            options.SendDefaultPii = false;
            options.MaxRequestBodySize = RequestSize.None;
            options.MaxBreadcrumbs = 0;
            options.AutoRegisterTracing = false;
            options.TracesSampleRate = null;
            options.ProfilesSampleRate = null;
            options.AddExceptionFilterForType<ApiErrorException>();
            options.SetBeforeSend(SanitizeException);
        });
    }

    // Keep type and code location only. Requests, user context and arbitrary exception text may contain secrets.
    private static SentryEvent? SanitizeException(SentryEvent original)
    {
        if (original.SentryExceptions == null) return null;

        return new SentryEvent
        {
            Level = original.Level,
            Release = original.Release,
            Environment = original.Environment,
            SentryExceptions = original.SentryExceptions.Select(exception => new SentryException
            {
                Type = exception.Type,
                Module = exception.Module,
                Stacktrace = exception.Stacktrace == null ? null : new SentryStackTrace
                {
                    Frames = exception.Stacktrace.Frames.Select(frame => new SentryStackFrame
                    {
                        Module = frame.Module,
                        Function = frame.Function,
                        LineNumber = frame.LineNumber
                    }).ToList()
                }
            }).ToArray()
        };
    }
}
