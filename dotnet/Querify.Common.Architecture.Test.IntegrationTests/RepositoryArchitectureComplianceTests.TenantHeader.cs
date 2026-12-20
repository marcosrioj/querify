using System.Text.RegularExpressions;
using Xunit;

namespace Querify.Common.Architecture.Test.IntegrationTests;

public partial class RepositoryArchitectureComplianceTests
{
    private const string HeaderParserPath =
        "dotnet/Querify.Common.Infrastructure.Core/Extensions/HttpContextTenantHeaderExtensions.cs";

    [Fact]
    public void TenantHeader_RejectsAdditionalReadsInsideTheParser()
    {
        var parser = File.ReadAllText(ToAbsolutePath(HeaderParserPath));
        const string extraRead =
            "public static bool Bypass(HttpContext context) => context.TryGetTenantIdFromHeader(out var tenantId);";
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
                .Replace("public static bool TryGetTenantIdFromHeader(this HttpContext context, out Guid tenantId)", "")
                .Replace("public static Guid GetTenantIdFromHeader(this HttpContext context) => " +
                         "context.TryGetTenantIdFromHeader(out var tenantId)", "");
        }

        return Regex.IsMatch(source, @"\b(?:Try)?GetTenantIdFromHeader\s*\(");
    }
}
