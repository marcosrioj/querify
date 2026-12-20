using Querify.Mcp.Server.Extensions;

namespace Querify.Mcp.Server;

public class Program
{
    public static async Task Main(string[] args)
    {
        var web = WebApplication.CreateBuilder(args);
        web.Services.AddQuerifyMcpServer(web.Configuration);
        web.Services.AddMcpOAuth(web.Configuration);
        var app = web.Build();
        app.MapQuerifyMcp();
        await app.RunAsync();
    }
}
