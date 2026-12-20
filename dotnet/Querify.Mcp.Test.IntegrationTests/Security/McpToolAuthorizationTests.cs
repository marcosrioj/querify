using Querify.Mcp.Common.Security;
using Xunit;

namespace Querify.Mcp.Test.IntegrationTests.Security;

public sealed class McpToolAuthorizationTests
{
    [Theory]
    [InlineData("qna_create_question", "knowledge:write")]
    [InlineData("task_create", "planning:write")]
    [InlineData("mail_send", "mail:send")]
    public void WriteRequiresScopeAndEnabledWrites(string tool, string scope)
    {
        var scopes = new HashSet<string> { scope };
        Assert.False(McpToolAuthorization.Allows(scopes, tool, false));
        Assert.False(McpToolAuthorization.Allows(new HashSet<string>(), tool, true));
        Assert.True(McpToolAuthorization.Allows(scopes, tool, true));
        Assert.False(McpToolAuthorization.Allows(scopes, "unknown", true));
    }
}
