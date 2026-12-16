using KleeneStar.Core.WebPolicies;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebIdentity;

namespace KleeneStar.Core.WebPermissions
{
    /// <summary>
    /// Permission enabling copying of an existing status.
    /// </summary>
    [Name("status_copy")]
    [Policy<StatusAdminPolicy>()]
    public sealed class StatusCopyPermission : IIdentityPermission
    {
    }

}
