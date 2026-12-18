using KleeneStar.Core.WebPolicies;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebIdentity;

namespace KleeneStar.Core.WebPermissions
{
    /// <summary>
    /// Permission authorizing the copying of an existing priority,
    /// including its rules and metadata.
    /// </summary>
    [Name("priority_copy")]
    [Policy<PriorityEditPolicy>()]
    [Policy<PriorityAdminPolicy>()]
    public sealed class PriorityCopyPermission : IIdentityPermission
    {
    }

}
