using System.Collections.Frozen;
using System.Security.Claims;
using Querify.Mcp.Common.Constants;

namespace Querify.Mcp.Common.Security;

public static class McpToolAuthorization
{
    // Keep an explicit allow-list. A new tool has no permissions until assigned to a scope.
    private static readonly FrozenDictionary<string, string> Scopes = new Dictionary<string, string[]>
    {
        ["knowledge:read"] = [
            "question_tags", "questions_list", "question_get",
            McpToolNames.QnAGetQuestion, McpToolNames.QnAGetSource, McpToolNames.QnAGetSpace,
            McpToolNames.QnAGetSourceGenerationRun, McpToolNames.QnAListQuestions, McpToolNames.QnAListSources,
            McpToolNames.QnAListSpaces, McpToolNames.QnASearch
        ],
        ["knowledge:write"] = [
            "question_create", "question_update", "question_delete",
            McpToolNames.QnAActivateAnswer, McpToolNames.QnACreateAnswer, McpToolNames.QnACreateQuestion,
            McpToolNames.QnACreateSource, McpToolNames.QnAGenerateSpaceFromSource,
            McpToolNames.QnALinkAnswerSource, McpToolNames.QnALinkQuestionSource
        ],
        ["planning:read"] = ["tasks_list", "task_occurrences", "events_list"],
        ["planning:write"] = [
            "task_create", "task_update", "task_completion", "task_delete",
            "event_create", "event_update", "event_completion", "event_delete"
        ],
        ["mail:read"] = [
            "mail_search", "mail_get", "mail_thread_get", "mail_attachment_get", "mail_labels_list",
            "mail_drafts_list", "mail_draft_get"
        ],
        ["mail:write"] = [
            "mail_draft_create", "mail_draft_update", "mail_draft_delete", "mail_label_create",
            "mail_label_update", "mail_label_delete", "mail_modify", "mail_trash"
        ],
        ["mail:send"] = ["mail_send", "mail_reply", "mail_forward", "mail_draft_send"],
        ["activity:read"] = ["activity_list"],
        ["activity:write"] = ["activity_append"],
        ["tenant:read"] = [
            McpToolNames.TenantGetBillingSummary, McpToolNames.TenantGetClientKey,
            McpToolNames.TenantGetProfile, McpToolNames.TenantGetSubscription,
            McpToolNames.TenantListMembers, McpToolNames.TenantListWorkspaces
        ]
    }.SelectMany(pair => pair.Value.Select(name => new KeyValuePair<string, string>(name, pair.Key)))
        .ToFrozenDictionary(StringComparer.Ordinal);

    public static IEnumerable<string> SupportedScopes(bool enableWriteTools) =>
        Scopes.Values.Distinct().Where(scope => enableWriteTools || !IsWrite(scope)).Order();

    public static bool IsWrite(string scope) => scope.EndsWith(":write", StringComparison.Ordinal) || scope == "mail:send";

    public static string? RequiredScope(string? tool) => tool == null ? null : Scopes.GetValueOrDefault(tool);

    public static HashSet<string> GrantedScopes(ClaimsPrincipal user) => user.FindAll("scope")
        .SelectMany(claim => claim.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        .ToHashSet(StringComparer.Ordinal);

    public static bool Allows(IReadOnlySet<string> scopes, string? toolName, bool enableWriteTools) =>
        RequiredScope(toolName) is { } scope && scopes.Contains(scope) && (enableWriteTools || !IsWrite(scope));
}
