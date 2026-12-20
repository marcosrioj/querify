using System.Reflection;
using ModelContextProtocol.Server;
using Querify.Mcp.Common.Constants;
using Querify.Mcp.Common.Security;
using Querify.Mcp.Server.Prompts;
using Querify.Mcp.Server.Tools;
using Xunit;

namespace Querify.Mcp.Test.IntegrationTests.Tools;

public sealed class McpToolMetadataTests
{
    [Fact]
    public void QnAToolsExposeExpectedStageThreeToolNames()
    {
        var toolNames = GetToolNames(typeof(QnATools));

        Assert.Equal(
            [
                McpToolNames.QnAActivateAnswer,
                McpToolNames.QnACreateAnswer,
                McpToolNames.QnACreateQuestion,
                McpToolNames.QnACreateSource,
                McpToolNames.QnAGenerateSpaceFromSource,
                McpToolNames.QnAGetQuestion,
                McpToolNames.QnAGetSource,
                McpToolNames.QnAGetSourceGenerationRun,
                McpToolNames.QnAGetSpace,
                McpToolNames.QnALinkAnswerSource,
                McpToolNames.QnALinkQuestionSource,
                McpToolNames.QnAListQuestions,
                McpToolNames.QnAListSources,
                McpToolNames.QnAListSpaces,
                McpToolNames.QnASearch
            ],
            toolNames);
    }

    [Fact]
    public void TenantToolsExposeReadOnlyStageOneToolNames()
    {
        var toolNames = GetToolNames(typeof(TenantTools));

        Assert.Equal(
            [
                McpToolNames.TenantGetBillingSummary,
                McpToolNames.TenantGetClientKey,
                McpToolNames.TenantGetProfile,
                McpToolNames.TenantGetSubscription,
                McpToolNames.TenantListMembers,
                McpToolNames.TenantListWorkspaces
            ],
            toolNames);
    }

    [Fact]
    public void AgentPromptsExposeExpectedStageOnePromptNames()
    {
        var promptNames = typeof(AgentPrompts)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Select(method => method.GetCustomAttribute<McpServerPromptAttribute>())
            .Where(attribute => attribute is not null)
            .Select(attribute => attribute!.Name)
            .Order(StringComparer.Ordinal)
            .ToList();

        Assert.Equal(
            [
                McpPromptNames.QnAAssistant,
                McpPromptNames.TenantAssistant
            ],
            promptNames);
    }

    [Fact]
    public void TenantToolsAreReadOnly()
    {
        var writeTools = typeof(TenantTools)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Select(method => method.GetCustomAttribute<McpServerToolAttribute>())
            .Where(attribute => attribute is not null && !attribute.ReadOnly)
            .Select(attribute => attribute!.Name)
            .ToList();

        Assert.Empty(writeTools);
    }

    [Fact]
    public void EveryToolHasAnExplicitScopeAndEveryWriteHonoursTheServerGate()
    {
        var tools = typeof(QnATools).Assembly.GetTypes()
            .Where(type => type.GetCustomAttribute<McpServerToolTypeAttribute>() != null)
            .SelectMany(type => type.GetMethods())
            .Select(method => method.GetCustomAttribute<McpServerToolAttribute>())
            .OfType<McpServerToolAttribute>().ToArray();
        Assert.Equal(59, tools.Length);
        Assert.Equal(tools.Length, tools.Select(tool => tool.Name).Distinct().Count());
        foreach (var tool in tools)
        {
            var scope = McpToolAuthorization.RequiredScope(tool.Name);
            Assert.NotNull(scope);
            Assert.False(McpToolAuthorization.Allows(new HashSet<string>(), tool.Name, true));
            var allowed = new HashSet<string> { scope };
            Assert.True(McpToolAuthorization.Allows(allowed, tool.Name, true));
            Assert.Equal(tool.ReadOnly, McpToolAuthorization.Allows(allowed, tool.Name, false));
        }
        Assert.False(McpToolAuthorization.Allows(new HashSet<string> { "knowledge:read" }, "unknown", true));
    }

    private static List<string?> GetToolNames(Type type)
    {
        return type
            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Select(method => method.GetCustomAttribute<McpServerToolAttribute>())
            .Where(attribute => attribute is not null)
            .Select(attribute => attribute!.Name)
            .Order(StringComparer.Ordinal)
            .ToList();
    }
}
