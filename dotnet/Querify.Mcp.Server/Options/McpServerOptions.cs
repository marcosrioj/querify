namespace Querify.Mcp.Server.Options;

public sealed class McpServerOptions
{
    public const string SectionName = "McpServer";

    public bool EnableWriteTools { get; set; }
    public int ToolResultMaxItems { get; set; } = 20;
}
