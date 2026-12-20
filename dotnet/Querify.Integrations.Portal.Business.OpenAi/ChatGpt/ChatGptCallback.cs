using System.Net;
using Microsoft.Extensions.Configuration;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;

namespace Querify.Integrations.Portal.Business.OpenAi.ChatGpt;

// The local plan flow uses a fixed loopback redirect. Return only a short-lived authorization code
// and state in the URL fragment. The authenticated Portal completes the exchange for the initiating user.
internal sealed class ChatGptCallback(IConfiguration configuration)
{
    internal int Port { get; init; } = 1456;
    public string Redirect => $"http://127.0.0.1:{Port}/auth/callback";

    private Uri? Workspace => configuration.GetValue<bool>("Integrations:ChatGpt:Local")
        && Uri.TryCreate(configuration["Integrations:PortalOrigin"], UriKind.Absolute, out var portal)
        && portal.IsLoopback && portal.Host is "localhost" or "127.0.0.1"
        && portal.Scheme is "http" or "https" && string.IsNullOrEmpty(portal.UserInfo)
            ? new Uri(portal, "/app/integrations/openai") : null;

    public bool Available => Workspace != null;

    public void Begin(string state, TimeSpan lifetime)
    {
        var workspace = Workspace ?? throw new ApiErrorException("chatgpt_unavailable", 503);
        var listener = new HttpListener();
        listener.Prefixes.Add($"http://127.0.0.1:{Port}/");
        try
        {
            listener.Start();
        }
        catch (HttpListenerException)
        {
            listener.Close();
            throw new ApiErrorException("chatgpt_callback_unavailable", 503);
        }
        using (ExecutionContext.SuppressFlow())
            _ = Task.Run(() => Listen(listener, workspace, state, lifetime, Port));
    }

    private static async Task Listen(HttpListener listener, Uri workspace, string state, TimeSpan lifetime, int port)
    {
        using var expiry = new CancellationTokenSource(lifetime);
        try
        {
            while (!expiry.IsCancellationRequested)
            {
                var incoming = await listener.GetContextAsync().WaitAsync(expiry.Token);
                using var response = incoming.Response;
                var request = incoming.Request;
                var query = request.QueryString;
                if (request.HttpMethod != "GET" || request.Headers["Host"] != $"127.0.0.1:{port}" ||
                    request.Url?.AbsolutePath != "/auth/callback" || query["state"] != state)
                {
                    response.StatusCode = 400;
                    continue;
                }

                var reply = query["code"] is { Length: > 0 and <= 4096 } code && query["error"] == null
                    ? $"state={state}&code={Uri.EscapeDataString(code)}" : "error=consent_denied";
                if (query["client_id"] is { Length: > 0 and <= 512 } client)
                    reply += $"&client_id={Uri.EscapeDataString(client)}";
                response.Headers["Cache-Control"] = "no-store";
                response.Headers["Referrer-Policy"] = "no-referrer";
                response.Redirect($"{workspace}#{reply}");
                return;
            }
        }
        catch (Exception error) when (error is OperationCanceledException or HttpListenerException or IOException)
        {
            // The saved attempt also expires, including if the browser never returns.
        }
        finally
        {
            listener.Close();
        }
    }
}
