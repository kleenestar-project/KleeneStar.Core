using KleeneStar.Core.WebPermissions;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebIdentity;

namespace KleeneStar.Core.WebPolicies
{
    /// <summary>
    /// Policy authorizing form model maintenance,
    /// including reading, updating, copying, and related operations.
    /// </summary>
    [Name("form_edit_policy")]
    [Permission<FormReadPermission>()]
    [Permission<FormUpdatePermission>()]
    [Permission<FormCopyPermission>()]
    public sealed class FormEditPolicy : IIdentityPolicy
    {
    }
}
