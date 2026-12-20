using System.Reflection;
using System.Text.Json;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Mcp.Common.Security;
using Querify.Planning.Portal.Business.Activity.Abstractions;

namespace Querify.Mcp.Server.Infrastructure;

internal sealed class McpInvocation(IServiceScopeFactory scopeFactory, IHttpContextAccessor http)
{
    internal const string DetailHint =
        "Explain the user's request and the reason in 1–2,000 characters. Required for writes. " +
        "Cite relevant question IDs and versions. Never include credentials or private content.";

    private static readonly IReadOnlyDictionary<string, HashSet<string>> Parameters =
        typeof(McpInvocation).Assembly.GetTypes()
            .Where(t => t.GetCustomAttribute<McpServerToolTypeAttribute>() != null)
            .SelectMany(t => t.GetMethods())
            .Where(m => m.GetCustomAttribute<McpServerToolAttribute>() != null)
            .ToDictionary(m => m.GetCustomAttribute<McpServerToolAttribute>()!.Name!,
                m => m.GetParameters()
                    .Where(p => p.ParameterType != typeof(CancellationToken) &&
                                p.ParameterType != typeof(McpInvocation) && (!p.ParameterType.IsInterface || p.ParameterType == typeof(IReadOnlyList<Guid>)))
                    .Select(p => p.Name!).ToHashSet(StringComparer.Ordinal), StringComparer.Ordinal);

    public Guid Id { get; private set; }
    public string Outcome { get; set; } = "Completed.";

    public string SentMail(string id, string what = "Email sent")
    {
        Outcome = $"{what}.";
        return id;
    }

    public string CreatedDraft(string id) { Outcome = "Gmail draft created."; return id; }
    public string CreatedLabel(string id) { Outcome = "Gmail label created."; return id; }

    public async Task<CallToolResult> Execute(CallToolRequestParams request, McpRequestContext access,
        Func<Task<CallToolResult>> dispatch, CancellationToken ct)
    {
        var name = request.Name;
        if (McpToolAuthorization.RequiredScope(name) is not { } scope)
            return Error("Unknown tool.");

        var args = request.Arguments;
        var detail = args?.TryGetValue("detail", out var value) == true && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
        var rejection = !McpToolAuthorization.Allows(access.Session.Scopes, name, access.WriteEnabled)
            ? "Insufficient scope or disabled tool."
            : args?.Any(arg => !Parameters[name].Contains(arg.Key)) == true
                ? "Unknown argument."
                : (McpToolAuthorization.IsWrite(scope) || args?.ContainsKey("detail") == true)
                  && !ActivityDetail.Valid(detail)
                    ? "Invalid detail. " + DetailHint
                    : null;

        // A failed command can leave pending EF changes. Do not save them with the audit outcome.
        await using var auditScope = scopeFactory.CreateAsyncScope();
        var log = auditScope.ServiceProvider.GetRequiredService<IActivityService>();
        Id = await log.Add(null, "mcp", name, "mcp", name, rejection ?? detail?.Trim() ?? "",
            ct, status: "started");
        if (http.HttpContext != null)
            http.HttpContext.Items["McpInteractionId"] = Id;
        var status = "failed";
        CallToolResult result;
        try
        {
            result = rejection == null ? await dispatch() : Error(rejection);
            if (result.IsError != true) status = "succeeded";
        }
        catch (OperationCanceledException)
        {
            status = "cancelled";
            throw;
        }
        catch (Exception error)
        {
            result = Error(error switch
            {
                ApiErrorException { ErrorCode: 409 } => "The record changed. Read it again before retrying.",
                ApiErrorException { ErrorCode: 404 } => "Record not found.",
                ApiErrorException { ErrorCode: 400 or 422 } => "Check the supplied fields and retry.",
                ApiErrorException { Message: "gmail_disconnected" } => "Connect Gmail in Integrations.",
                ApiErrorException { Message: "gmail_send_unconfirmed" } => "Check Gmail Sent before retrying.",
                McpException => "The request was rejected. Check the arguments and permissions.",
                _ => "Tool failed. Check the current state before retrying."
            });
        }
        finally
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await log.Add(null, "mcp", name, "mcp", name, status == "succeeded"
                ? Outcome : rejection ?? "Verify the current state before retrying.", timeout.Token, Id, status);
        }

        if (!await access.StillAuthorized(ct))
            return Error("Workspace access denied.");

        result.Meta ??= new();
        result.Meta["interactionId"] = Id.ToString("D");
        result.Content = [..result.Content, new TextContentBlock { Text = $"Interaction {Id:D}." }];
        return result;
    }

    private static CallToolResult Error(string message) => new()
    {
        IsError = true, Content = [new TextContentBlock { Text = message }]
    };
}
