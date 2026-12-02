using KleeneStar.Model.Entities;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebFragment;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment.HierarchyPath
{
    /// <summary>
    /// The content of the dialog managing the hierarchy paths of a view: the caller's paths on
    /// the master side, the selected path - or a new one - with its tabs on the detail side.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The master side is a list over <c>/api/1/hierarchypaths/list</c>; each entry hands its
    /// edit form to the master-detail composite, which keeps the selection. The detail side
    /// loads the edit page and embeds its content region, so a path is saved by the same form
    /// the endpoint already checks.
    /// </para>
    /// <para>
    /// The host carries what the client controller (<c>kleenestar.core.hierarchy.path.manage.js</c>)
    /// needs to tie the halves together: the address creating a path under a placeholder name,
    /// the address of the edit form, and the path to open first (<c>id</c>, or <c>new</c> to
    /// create one). It adds the button creating a path, saves every change at once, reloads the
    /// list after a save or a removal and keeps the saved path selected.
    /// </para>
    /// <para>
    /// The ids are its own rather than those of <c>ListDetailControl</c>: the dialog opens over a
    /// table page that may show such a composite itself, and the list entries address the
    /// composite by id.
    /// </para>
    /// </remarks>
    [Section<SectionContentPreferences>]
    [Scope<global::KleeneStar.Core.WWW.HierarchyPaths.Index>]
    [Cache]
    public sealed class HierarchyPathManageFragment : FragmentControlPanel
    {
        /// <summary>
        /// The class the dialog copies the content by.
        /// </summary>
        public const string ContentClass = "ks-hierarchypath-manage";

        /// <summary>
        /// The id of the master-detail composite, which the list entries address.
        /// </summary>
        public const string MasterDetailId = "ks-hierarchypath-md";

        /// <summary>
        /// The id of the list of paths.
        /// </summary>
        public const string ListId = "ks-hierarchypath-list";

        /// <summary>
        /// The id of the frame the forms are loaded into.
        /// </summary>
        public const string FrameId = "ks-hierarchypath-frame";

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public HierarchyPathManageFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
        }

        /// <summary>
        /// Renders the composite for the view the request names; nothing for nobody signed in or
        /// without a view.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree.</param>
        /// <returns>The HTML node, or null.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            var request = renderContext?.Request;

            if (CoreHub.SessionManager.GetCurrentIdentityId(request) == System.Guid.Empty)
            {
                return null;
            }

            var list = HierarchyPathService.With(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.HierarchyPaths.List>()?.ToString(), request);
            // a new path is created at once, under a placeholder name, and opened like any other
            var create = HierarchyPathService.Resolve(renderContext) is { } api ? api + "&placeholder=true" : null;
            var edit = HierarchyPathService.With(CoreHub.GetUri<global::KleeneStar.Core.WWW.HierarchyPaths.Edit>()?.ToString(), request);

            if (list is null || create is null || edit is null)
            {
                return null;
            }

            var paths = new ControlDataList(ListId)
            {
                Selectable = _ => true,
                Title = _ => "kleenestar.core:hierarchypath.manage.list",
                ServiceFactory = _ => DataServiceDescriptor.QueryData(list)
            };

            var masterDetail = new ControlMasterDetail(MasterDetailId, paths)
            {
                // the forms are regular pages, so the frame embeds their content region only
                Detail = new ControlFrame(FrameId)
                {
                    Selector = _ => "#wx-content-main"
                },
                EmptyState = new ControlEmptyState()
                {
                    Icon = _ => new IconSitemap(),
                    Title = _ => "kleenestar.core:hierarchypath.manage.empty.title",
                    Message = _ => "kleenestar.core:hierarchypath.manage.empty.message"
                },
                Closable = _ => false,
                MasterInitialSize = _ => 240,
                Unit = _ => TypeSizeUnit.Pixel,
                // the composite sits in a dialog, which hands no height down, so it brings one
                Fill = _ => false,
                Styles =
                [
                    "--wx-master-detail-height: 62vh;",
                    "min-height: 24rem;"
                ]
            };

            var selected = request?.GetParameter("id")?.Value;

            var host = new HtmlElementTextContentDiv(masterDetail.Render(renderContext, visualTree))
            {
                // the registry strips the class it adopts the host by; the second one stays for
                // the stylesheet
                Class = "wx-kleenestar-hierarchypath-manage ks-hierarchypath-manager"
            }
                .AddUserAttribute("data-create-uri", create)
                .AddUserAttribute("data-edit-uri", edit + "&id={id}")
                .AddUserAttribute("data-select", string.IsNullOrWhiteSpace(selected) || selected == "null" ? null : selected);

            // the page dialog copies the children of the element it selects, not the element
            // itself, so the controller host sits inside the selected wrapper
            return new HtmlElementTextContentDiv(host)
            {
                Class = ContentClass
            };
        }
    }
}
