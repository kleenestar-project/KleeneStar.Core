using KleeneStar.Core.WebPolicies;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebIdentity;

namespace KleeneStar.Core.WebPermissions
{
    /// <summary>
    /// Represents a permission that authorizes copying of a workspace.
    /// </summary>
    [Name("workspace_copy")]
    [Policy<WorkspaceAdminPolicy>()]
    public sealed class WorkspaceCopyPermission : IIdentityPermission
    {
    }

}
