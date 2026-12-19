using WebExpress.WebApp.WebPage;
using WebExpress.WebApp.WebScope;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebPage;
using WebExpress.WebCore.WebScope;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.SavedSearch._savedsearchid_
{
    /// <summary>
    /// Modal host page for the "share saved search" form: whom it is shared with to view and
    /// to edit (<see cref="WebFragment.SavedSearch.SavedSearchShareFormFragment"/>). Opened from
    /// the "…" menu beside the search; only the owner may open it
    /// (<see cref="WebPermission.RouteAuthorization"/>).
    /// </summary>
    [WebIcon<IconShareNodes>]
    [Title("kleenestar.core:search.saved.share.title")]
    [Scope<IScopeGeneral>]
    public sealed class Share : IPage<VisualTreeWebApp>, IScope
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Share()
        {
        }

        /// <summary>
        /// Processing of the resource.
        /// </summary>
        /// <param name="renderContext">The context for rendering the page.</param>
        /// <param name="visualTree">The visual tree of the web application.</param>
        public void Process(IRenderContext renderContext, VisualTreeWebApp visualTree)
        {
        }
    }
}
