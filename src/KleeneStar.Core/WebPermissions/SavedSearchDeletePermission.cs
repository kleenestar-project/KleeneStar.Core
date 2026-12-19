using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebIdentity;

namespace KleeneStar.Core.WebPermissions
{
    /// <summary>
    /// Permission to delete a saved search. Held by its owner alone; no policy carries it, since a
    /// saved search is shared rather than granted.
    /// </summary>
    [Name("savedsearch_delete")]
    public sealed class SavedSearchDeletePermission : IIdentityPermission
    {
    }
}
