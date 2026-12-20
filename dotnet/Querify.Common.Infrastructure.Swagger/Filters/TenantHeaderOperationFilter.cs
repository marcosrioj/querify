using Querify.Common.Infrastructure.Core.Middleware;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Querify.Common.Infrastructure.Swagger.Filters;

public sealed class TenantHeaderOperationFilter(EndpointDataSource endpoints) : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        // Host conventions are applied to the endpoint after MVC creates the action descriptor.
        if (!endpoints.Endpoints.Any(endpoint =>
                endpoint.Metadata.GetMetadata<ControllerActionDescriptor>()?.Id == context.ApiDescription.ActionDescriptor.Id &&
                TenantResolutionMiddleware.RequiresWorkspace(endpoint.Metadata)))
            return;

        operation.Parameters ??= new List<IOpenApiParameter>();

        if (operation.Parameters.Any(parameter =>
                parameter.In == ParameterLocation.Header &&
                string.Equals(parameter.Name, TenantResolutionMiddleware.TenantHeaderName,
                    StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        operation.Parameters.Add(new OpenApiParameter
        {
            Name = TenantResolutionMiddleware.TenantHeaderName,
            In = ParameterLocation.Header,
            Required = true,
            Description = "Tenant identifier resolved by middleware. Example: 11111111-1111-1111-1111-111111111111",
            Schema = new OpenApiSchema
            {
                Type = JsonSchemaType.String,
                Format = "uuid"
            }
        });
    }
}