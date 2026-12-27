using KleeneStar.Core.WebFragment.Search;
using KleeneStar.Core.WebRestApi;
using WebExpress.WebApp.WebPage;
using WebExpress.WebApp.WebScope;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebPage;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Search
{
    /// <summary>
    /// Global search page — searches objects across every workspace. The search bar,
    /// results table, and pagination are contributed by the view fragments scoped to this
    /// page; the saved searches are contributed by the sidebar fragments.
    /// </summary>
    /// <remarks>
    /// When invoked with a <c>use</c> query parameter (the id of a saved search that was
    /// run, see <see cref="SavedSearchRun"/>), the page is titled by that saved search and, for
    /// its owner, stamps it as just used so the navigation dropdown's "recently used" ordering
    /// stays current.
    /// <para>
    /// A term (<c>q</c>) that is the key of an object the caller may read does not search: it
    /// redirects to the page of that object, which is what entering a key in the header search
    /// box does.
    /// </para>
    /// </remarks>
    [WebIcon<IconMagnifyingGlass>]
    [Title("kleenestar.core:search.title")]
    [Scope<IScopeGeneral>]
    public sealed class Index : IPage<VisualTreeWebApp>, IScopeGeneral
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Index()
        {
        }

        /// <summary>
        /// Processing of the resource.
        /// </summary>
        /// <param name="renderContext">The context for rendering the page.</param>
        /// <param name="visualTree">The visual tree of the web application.</param>
        public void Process(IRenderContext renderContext, VisualTreeWebApp visualTree)
        {
            visualTree.Title = "kleenestar.core:search.title";
            visualTree.Content.MainPanel.Headline.Title = "kleenestar.core:search.headline";

            // a saved search the caller may see names the page; one they may not see is not
            // run at all, so the page stays the plain search
            var request = renderContext?.Request;
            var savedSearch = SavedSearchRun.Resolve(request);

            if (savedSearch is null)
            {
                OpenByKey(request?.GetParameter(SearchViewSearchFragment.QueryParameter)?.Value);

                return;
            }

            visualTree.Title = savedSearch.Name;
            visualTree.Content.MainPanel.Headline.Title = savedSearch.Name;

            // the recently-used list is the owner's; running a search somebody shared does not
            // reorder theirs
            if (SavedSearchAuthorization.IsOwner(savedSearch, request))
            {
                CoreHub.SavedSearchManager.RecordUse(savedSearch.Id);
            }
        }

        /// <summary>
        /// Redirects to the page of the object whose current or former key is the search term.
        /// The object is read narrowed, so a key the caller may not read stays a plain search.
        /// </summary>
        /// <param name="term">The search term, or null.</param>
        private static void OpenByKey(string term)
        {
            var @object = CoreHub.ObjectManager?.GetObjectByKey(term?.Trim());
            var uri = CoreHub.ObjectKindManager?.ResolveDetailUri(@object);

            if (uri is not null)
            {
                throw new RedirectException(uri);
            }
        }
    }
}
