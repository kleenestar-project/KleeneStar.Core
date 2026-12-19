using KleeneStar.Core.WebPermissions;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebIdentity;

namespace KleeneStar.Core.WebPolicies
{
    /// <summary>
    /// Policy providing full administrative control over class definitions,
    /// including creation, modification, deletion, copying, import/export,
    /// and permission management.
    /// </summary>
    [Name("class_admin_policy")]
    [Permission<ClassCreatePermission>()]
    [Permission<ClassReadPermission>()]
    [Permission<ClassUpdatePermission>()]
    [Permission<ClassDeletePermission>()]
    [Permission<ClassCopyPermission>()]
    [Permission<ClassImportPermission>()]
    [Permission<ClassExportPermission>()]
    [Permission<ClassManagePermissionsPermission>()]
    [Permission<SecurityLevelReadPermission>()]
    [Permission<SecurityLevelCreatePermission>()]
    [Permission<SecurityLevelUpdatePermission>()]
    [Permission<SecurityLevelDeletePermission>()]
    [Permission<SecurityLevelCopyPermission>()]
    public sealed class ClassAdminPolicy : IIdentityPolicy
    {
    }
}
