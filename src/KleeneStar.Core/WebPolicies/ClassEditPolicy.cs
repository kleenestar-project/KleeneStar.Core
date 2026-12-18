using KleeneStar.Core.WebPermissions;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebIdentity;

namespace KleeneStar.Core.WebPolicies
{
    /// <summary>
    /// Policy allowing creation and modification of class definitions,
    /// including copying and updating metadata or fields.
    /// </summary>
    [Name("class_edit_policy")]
    [Permission<ClassCreatePermission>()]
    [Permission<ClassReadPermission>()]
    [Permission<ClassUpdatePermission>()]
    [Permission<ClassCopyPermission>()]
    [Permission<SecurityLevelReadPermission>()]
    [Permission<SecurityLevelCreatePermission>()]
    [Permission<SecurityLevelUpdatePermission>()]
    [Permission<SecurityLevelCopyPermission>()]
    public sealed class ClassEditPolicy : IIdentityPolicy
    {
    }
}
