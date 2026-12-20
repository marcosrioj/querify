namespace Querify.Models.Common.Enums;

/// <summary>
/// Identifies the Querify module that owns a tenant, request context, or module-specific data boundary.
/// </summary>
public enum ModuleEnum
{
    /// <summary>
    /// Owns control-plane metadata such as tenants, users, billing, entitlements, and module connection mapping.
    /// </summary>
    Tenant = 1,

    /// <summary>
    /// Owns approved knowledge, questions, answers, sources, tags, public signals, and QnA workflow state.
    /// </summary>
    QnA = 6,

    Planning = 11,
    Integrations = 16
}
