using System.Text.RegularExpressions;
using Xunit;

namespace Querify.Common.Architecture.Test.IntegrationTests;

public partial class RepositoryArchitectureComplianceTests
{
    private const string HeaderParserPath =
        "dotnet/Querify.Common.Infrastructure.Core/Extensions/HttpContextTenantHeaderExtensions.cs";

    [Theory]
    [InlineData("context.TryGetTenantIdFromHeader(out var tenantId)")]
    [InlineData("context.Request.Headers.ContainsKey(TenantResolutionMiddleware.TenantHeaderName)")]
    public void TenantHeader_RejectsAdditionalReadsInsideTheParser(string read)
    {
        var parser = File.ReadAllText(ToAbsolutePath(HeaderParserPath));
        var extraRead = $"public static bool Bypass(HttpContext context) => {read};";
        Assert.False(CallsTenantHeaderOutsideMiddleware(HeaderParserPath, parser));
        var modified = parser.Insert(parser.LastIndexOf('}'), extraRead);
        Assert.True(CallsTenantHeaderOutsideMiddleware(HeaderParserPath, modified));
    }

    [Fact]
    public void TenantHeader_OnlyAccessMiddlewareMayReadTheWorkspaceHeader()
    {
        var failures = EnumerateDotnetFiles("*.cs")
            .Where(path => !path.Contains(".Test.", StringComparison.Ordinal))
            .Where(path => CallsTenantHeaderOutsideMiddleware(ToRelativePath(path), File.ReadAllText(path)))
            .Select(ToRelativePath)
            .ToList();

        Assert.True(failures.Count == 0, BuildFailureMessage(failures));
    }

    [Theory]
    [InlineData("var tenant = HttpContext.GetTenantIdFromHeader();")]
    [InlineData("http.TryGetTenantIdFromHeader (out var tenant);")]
    [InlineData("HttpContextTenantHeaderExtensions.GetTenantIdFromHeader(http);")]
    [InlineData("var id = context.Request.Headers[\"X-Tenant-Id\"];")]
    [InlineData("request.Headers.TryGetValue(TenantResolutionMiddleware.TenantHeaderName, out var id);")]
    [InlineData("Request.Headers.ContainsKey(\"x-tenant-id\");")]
    [InlineData("[FromHeader(Name = \"X-Tenant-Id\")] Guid tenantId")]
    public void TenantHeader_RejectsCallsOutsideTheAllowedPaths(string source)
    {
        Assert.True(CallsTenantHeaderOutsideMiddleware("dotnet/Feature/Controllers/TenantResolutionMiddleware.cs", source));
    }

    private static bool CallsTenantHeaderOutsideMiddleware(string path, string source)
    {
        if (path is "dotnet/Querify.Common.Infrastructure.Core/Middleware/TenantResolutionMiddleware.cs"
            or "dotnet/Querify.Mcp.Server/Infrastructure/McpHttpAccess.cs")
            return false;

        if (path == HeaderParserPath)
        {
            // Match the delegation together with its declaration so a second identical call is still detected.
            source = Regex.Replace(source, @"\s+", " ")
                .Replace("public static bool TryGetTenantIdFromHeader(this HttpContext context, out Guid tenantId) " +
                         "{ tenantId = Guid.Empty; var values = context.Request.Headers[TenantResolutionMiddleware.TenantHeaderName];", "")
                .Replace("public static Guid GetTenantIdFromHeader(this HttpContext context) => " +
                         "context.TryGetTenantIdFromHeader(out var tenantId) ? tenantId : throw new ApiErrorException(" +
                         "context.Request.Headers.ContainsKey(TenantResolutionMiddleware.TenantHeaderName)", "");
        }

        return Regex.IsMatch(source, @"\b(?:Try)?GetTenantIdFromHeader\s*\(") ||
               Regex.IsMatch(source,
                   @"(?:\bHeaders\s*(?:\[|\.\s*(?:TryGetValue|ContainsKey)\s*\()|\bFromHeader\s*\(\s*Name\s*=)" +
                   @"\s*(?:""X-Tenant-Id""|(?:TenantResolutionMiddleware\.)?TenantHeaderName\b)",
                   RegexOptions.IgnoreCase);
    }
}
