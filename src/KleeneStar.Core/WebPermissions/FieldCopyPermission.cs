using KleeneStar.Core.WebPolicies;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebIdentity;

namespace KleeneStar.Core.WebPermissions
{
    /// <summary>
    /// Permission authorizing the copying of an existing field,
    /// including its configuration and metadata.
    /// </summary>
    [Name("field_copy")]
    [Policy<FieldAdminPolicy>()]
    public sealed class FieldCopyPermission : IIdentityPermission
    {
    }

}
