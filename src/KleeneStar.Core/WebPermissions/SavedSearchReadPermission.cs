using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebIdentity;

namespace KleeneStar.Core.WebPermissions
{
    /// <summary>
    /// Permission to see a saved search somebody else owns and to run it. Held by the owner and by
    /// whom its view or edit list names (<c>SavedSearch.SharedWith</c>, <c>SharedEditWith</c>); no
    /// policy carries it, since a saved search is shared rather than granted.
    /// </summary>
    [Name("savedsearch_read")]
    public sealed class SavedSearchReadPermission : IIdentityPermission
    {
    }
}
