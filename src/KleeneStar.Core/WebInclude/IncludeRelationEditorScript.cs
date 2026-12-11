using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebInclude;

namespace KleeneStar.Core.WebInclude
{
    /// <summary>
    /// Includes the relation administration that follows the search box and the quickfilter bar
    /// of the class relations page.
    /// </summary>
    [Asset("/assets/js/kleenestar.core.relation.editor.js")]
    [Scope<global::KleeneStar.Core.WWW.Relations._classid_.Index>]
    public sealed class IncludeRelationEditorScript : IInclude
    {
    }
}
