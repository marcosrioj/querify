using Microsoft.OpenApi;
using Querify.Common.EntityFramework.Tenant.Extensions;
using Querify.Common.Infrastructure.ApiErrorHandling.Extensions;
using Querify.Common.Infrastructure.Core.Abstractions;
using Querify.Common.Infrastructure.MediatR.Extensions;
using Querify.Common.Infrastructure.Mvc.Filters;
using Querify.Common.Infrastructure.Sentry.Extensions;
using Querify.Common.Infrastructure.Swagger.Controller;
using Querify.Common.Infrastructure.Swagger.Extensions;
using Querify.Integrations.Public.Business.Mail.Controllers;
using Querify.Tenant.Public.Api.Extensions;
using Querify.Tenant.Public.Api.Infrastructure;
using Querify.Tenant.Public.Business.Billing.Controllers;

namespace Querify.Tenant.Public.Api;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Host.UseDefaultServiceProvider(opt =>
        {
            opt.ValidateOnBuild = true;
            opt.ValidateScopes = true;
        });

        builder.Services.AddOpenApi(options => options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_1);
        builder.Services.AddSwagger(builder.Configuration);
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ISessionService, TenantPublicSessionService>();
        builder.Services.AddTenantDb(builder.Configuration.GetConnectionString("TenantDb"));

        builder.Services.AddLogging(c =>
        {
            c.SetMinimumLevel(LogLevel.Information);
            c.AddConsole();
        });

        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddFeatures(builder.Configuration);
        builder.Services.AddMediatRLogging();
        builder.AddConfiguredSentry();

        // Mail processing reuses Portal services. Only discover the shared version and public controllers.
        builder.Services.AddControllers(options => options.Filters.Add(new StringTrimmingActionFilter()))
            .ConfigureApplicationPartManager(parts => parts.ApplicationParts.Clear())
            .AddApplicationPart(typeof(VersionController).Assembly)
            .AddApplicationPart(typeof(BillingWebhookController).Assembly)
            .AddApplicationPart(typeof(MailPushController).Assembly);

        var app = builder.Build();

        app.UseApiErrorHandlingMiddleware();
        app.UseRouting();

        if (!app.Environment.IsProduction())
        {
            app.UseSwagger();
            app.UseSwaggerUI();
            app.MapOpenApi();
        }

        app.MapControllers();

        app.Run();
    }
}
