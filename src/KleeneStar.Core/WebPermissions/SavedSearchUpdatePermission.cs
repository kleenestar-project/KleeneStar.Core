using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebIdentity;

namespace KleeneStar.Core.WebPermissions
{
    /// <summary>
    /// Permission to change the name, the query, the description and the columns of a saved
    /// search. Held by the owner and by whom its edit list names (<c>SavedSearch.SharedEditWith</c>);
    /// no policy carries it, since a saved search is shared rather than granted.
    /// </summary>
    [Name("savedsearch_update")]
    public sealed class SavedSearchUpdatePermission : IIdentityPermission
    {
    }
}
