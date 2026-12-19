using KleeneStar.Core.WebPolicies;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebIdentity;

namespace KleeneStar.Core.WebPermissions
{
    /// <summary>
    /// Permission authorizing the copying of an existing form,
    /// producing a new active version.
    /// </summary>
    [Name("form_copy")]
    [Policy<FormEditPolicy>()]
    [Policy<FormAdminPolicy>()]
    public sealed class FormCopyPermission : IIdentityPermission
    {
    }

}
