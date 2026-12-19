using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebInclude;

namespace KleeneStar.Core.WebInclude
{
    /// <summary>
    /// Includes the row templates of the entry-path lists (my issues, organization issues, shared
    /// with me, watched), which draw the items of their data lists.
    /// </summary>
    [Asset("/assets/js/kleenestar.core.landing.row.js")]
    [Scope<global::KleeneStar.Core.WWW.Mine.Index>]
    [Scope<global::KleeneStar.Core.WWW.Organization.Index>]
    [Scope<global::KleeneStar.Core.WWW.Shared.Index>]
    [Scope<global::KleeneStar.Core.WWW.Watched.Index>]
    public sealed class IncludeLandingRowScript : IInclude
    {
    }
}
