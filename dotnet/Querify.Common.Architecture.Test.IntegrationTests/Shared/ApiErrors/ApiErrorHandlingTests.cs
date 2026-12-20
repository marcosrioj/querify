using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Common.Infrastructure.ApiErrorHandling.Middleware;
using Xunit;

namespace Querify.Common.Architecture.Test.IntegrationTests.Shared.ApiErrors;

public class ApiErrorHandlingTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ApiErrorResponse_PreservesPascalCaseAndSerializedData(bool withData)
    {
        var context = new DefaultHttpContext();
        using var body = new MemoryStream();
        context.Response.Body = body;
        var error = new ApiErrorException("Invalid status.", StatusCodes.Status422UnprocessableEntity,
            withData ? new { Field = "Status" } : null);

        await new ApiErrorHandlingMiddleware(_ => throw error).Invoke(context);

        Assert.Equal(422, context.Response.StatusCode);
        Assert.Equal("application/json", context.Response.ContentType);
        body.Position = 0;
        using var json = await JsonDocument.ParseAsync(body);
        var result = json.RootElement;
        Assert.Equal(422, result.GetProperty("ErrorCode").GetInt32());
        Assert.Equal("Invalid status.", result.GetProperty("MessageError").GetString());
        Assert.Equal(withData ? """{"Field":"Status"}""" : null, result.GetProperty("Data").GetString());
    }
}
