using System;
using WebExpress.WebApp.WebControl;
using WebExpress.WebCore.WebEndpoint;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebUri;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebHierarchy
{
    /// <summary>
    /// Builds the Quickhierarchy chip a table's quickbar offers its hierarchy paths with.
    /// </summary>
    /// <remarks>
    /// The chip loads its options from the table endpoint (<c>?arrange</c>), starts on the
    /// parent/child preset (its entry <i>None</i> is the flat list). Its menu lists the paths
    /// under the sections the endpoint names (built-in, the caller's own, shared with the
    /// caller), with a search field and favorite toggles that list the favorite paths first. Its last entry,
    /// <i>Manage…</i>, opens the dialog managing the caller's paths
    /// (<see cref="WebFragment.HierarchyPath.HierarchyPathModalFragment"/>), on the active path
    /// when it is one of the caller's. The dialog is told the view and its context the same way
    /// the quickfilter dialogs are.
    /// </remarks>
    public static class HierarchyPathChip
    {
        /// <summary>
        /// Creates the chip of a table.
        /// </summary>
        /// <typeparam name="TTable">The table endpoint.</typeparam>
        /// <param name="viewKey">The view the paths are stored under.</param>
        /// <param name="context">Returns the context narrowing the view (a workspace key, an insight id).</param>
        /// <returns>The chip.</returns>
        public static ControlDataQuickhierarchyItem Build<TTable>(string viewKey, Func<IRenderControlContext, string> context)
            where TTable : IEndpoint
        {
            return new ControlDataQuickhierarchyItem()
            {
                Text = _ => "kleenestar.core:hierarchypath.chip.label",
                Icon = _ => new IconSitemap(),
                RestEndpoint = renderContext => CoreHub.GetUri<TTable>()?.BindParameters(renderContext.Request),
                Default = _ => HierarchyPathPresets.Parent,
                Searchable = _ => true,
                AllowFavorites = _ => true,
                // nobody signed in defines nothing, so the chip offers no entry leading to a
                // refusal; the chip appends the active path as id when it is the caller's own
                ManageAction = renderContext => CoreHub.SessionManager.GetCurrentIdentityId(renderContext.Request) == Guid.Empty
                    ? null
                    : new ActionModal
                    (
                        global::KleeneStar.Core.WebFragment.HierarchyPath.HierarchyPathModalFragment.ModalId,
                        ManageUri(viewKey, context?.Invoke(renderContext), renderContext.Request),
                        TypeModalSize.ExtraLarge
                    )
            };
        }

        /// <summary>
        /// Returns the address of the dialog managing the caller's paths of a view and context.
        /// </summary>
        /// <remarks>
        /// A tab template renders the chip once for every tab, so the chip of a tab is told the
        /// address of its own tab - the context narrowed by the tab, see
        /// <see cref="HierarchyPathContext"/> - by the tab endpoint, through the binding
        /// <see cref="ManageBinding"/>.
        /// </remarks>
        /// <param name="viewKey">The view the paths are stored under.</param>
        /// <param name="context">The context narrowing the view.</param>
        /// <param name="request">The request supplying the route parameters.</param>
        /// <returns>The address.</returns>
        public static IUri ManageUri(string viewKey, string context, IRequest request)
        {
            return CoreHub.GetUri<global::KleeneStar.Core.WWW.HierarchyPaths.Index>()?
                .BindParameters(request)
                .Concat($"?view={Uri.EscapeDataString(viewKey)}&context={Uri.EscapeDataString(context ?? string.Empty)}");
        }

        /// <summary>
        /// The key of the tab binding carrying <see cref="ManageUri"/> of the tab.
        /// </summary>
        public const string ManageBinding = "hierarchymanage";
    }
}
