using System;
using System.Linq;
using WebExpress.WebApp.WebScope;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebFragment;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment
{
    /// <summary>
    /// Tells the editor's KleeneStar add-ons (<c>Assets/js/editor/addons/*.js</c>) where to read
    /// what they show: the address of <c>/api/1/editor/objects</c> in
    /// <c>&lt;meta name="kleenestar.editor.objects"&gt;</c>, that of an object's pictures
    /// <c>/api/1/editor/media</c> in <c>&lt;meta name="kleenestar.editor.media"&gt;</c> and that of the news feed
    /// <c>/api/1/blogs/feed</c> in <c>&lt;meta name="kleenestar.editor.news"&gt;</c>. It also names
    /// the addresses of the objects' own pages, by which the editor recognizes a pasted link.
    /// </summary>
    /// <remarks>
    /// The add-ons run wherever a document is edited or read - an object page, a dialog, a
    /// preview pane - and the application's base path is not something a script can know.
    /// The meta reaches the head although the fragment renders in the body, the same way the
    /// object id does (<see cref="Object.ObjectRefreshFragment"/>); the fragment itself
    /// renders nothing.
    /// </remarks>
    [Section<SectionContentPrimary>]
    [Scope<IScopeGeneral>]
    [Scope<IScopeAdmin>]
    [Cache]
    public sealed class EditorAddonMetaFragment : FragmentControlPanel
    {
        /// <summary>
        /// The name of the meta element carrying the address.
        /// </summary>
        public const string MetaName = "kleenestar.editor.objects";

        /// <summary>
        /// The name of the meta element carrying the address of the pictures of an object.
        /// </summary>
        public const string MediaMetaName = "kleenestar.editor.media";

        /// <summary>
        /// The name of the meta element carrying the address of the news feed.
        /// </summary>
        public const string NewsMetaName = "kleenestar.editor.news";

        /// <summary>
        /// The name of the meta element carrying the address the content of other pages is read from.
        /// </summary>
        public const string IncludeMetaName = "kleenestar.editor.include";

        /// <summary>
        /// The name of the meta element carrying the address the changes of a page are read from.
        /// </summary>
        public const string HistoryMetaName = "kleenestar.editor.history";

        /// <summary>
        /// The name of the meta element carrying the address labels are read from.
        /// </summary>
        public const string LabelsMetaName = "kleenestar.editor.labels";

        /// <summary>
        /// The name of the meta element carrying the address the plan of objects is read from.
        /// </summary>
        public const string PlanMetaName = "kleenestar.editor.plan";

        /// <summary>
        /// The name of the meta element carrying the address what an author can choose in the
        /// settings of an add-on is found at.
        /// </summary>
        public const string ChoicesMetaName = "kleenestar.editor.choices";

        /// <summary>
        /// The name of the meta element carrying the address the WQL prompt in the settings of an
        /// add-on completes and checks a statement at.
        /// </summary>
        public const string WqlMetaName = "kleenestar.editor.wql";

        /// <summary>
        /// The name of the meta element carrying the addresses the detail pages of the objects
        /// begin with, one per object kind and separated by blanks. The key of the object follows,
        /// so a script tells the address of an object from any other one.
        /// </summary>
        public const string PagesMetaName = "kleenestar.editor.pages";

        /// <summary>
        /// A key that stands for any other while the address of a detail page is taken apart.
        /// </summary>
        private const string AnyKey = "KEY-0";

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public EditorAddonMetaFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
        }

        /// <summary>
        /// Writes the meta element and renders nothing.
        /// </summary>
        /// <param name="renderContext">The render context.</param>
        /// <param name="visualTree">The visual tree.</param>
        /// <returns>Always <see langword="null"/>.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            AddMeta<global::KleeneStar.Core.WWW.Api._1_.Editor.Objects>(visualTree, MetaName);
            AddMeta<global::KleeneStar.Core.WWW.Api._1_.Editor.Media>(visualTree, MediaMetaName);
            AddMeta<global::KleeneStar.Core.WWW.Api._1_.Blogs.Feed>(visualTree, NewsMetaName);
            AddMeta<global::KleeneStar.Core.WWW.Api._1_.Editor.Include>(visualTree, IncludeMetaName);
            AddMeta<global::KleeneStar.Core.WWW.Api._1_.Editor.History>(visualTree, HistoryMetaName);
            AddMeta<global::KleeneStar.Core.WWW.Api._1_.Editor.Labels>(visualTree, LabelsMetaName);
            AddMeta<global::KleeneStar.Core.WWW.Api._1_.Editor.Plan>(visualTree, PlanMetaName);
            AddMeta<global::KleeneStar.Core.WWW.Api._1_.Editor.Choices>(visualTree, ChoicesMetaName);
            AddMeta<global::KleeneStar.Core.WWW.Api._1_.Objects.Wql>(visualTree, WqlMetaName);
            visualTree?.AddMeta(PagesMetaName, string.Join(' ', CoreHub.ObjectKindManager.Kinds
                .Select(x => x.DetailUri(AnyKey)?.ToString())
                .Where(x => x is not null && x.EndsWith("/" + AnyKey, StringComparison.Ordinal))
                .Select(x => x[..^AnyKey.Length])
                .Distinct()));

            return null;
        }

        /// <summary>
        /// Names the address of an endpoint in a meta element, when the page has the endpoint.
        /// </summary>
        /// <typeparam name="T">The endpoint.</typeparam>
        /// <param name="visualTree">The visual tree of the page.</param>
        /// <param name="name">The name of the meta element.</param>
        private static void AddMeta<T>(IVisualTreeControl visualTree, string name)
            where T : class, WebExpress.WebCore.WebEndpoint.IEndpoint
        {
            var uri = CoreHub.GetUri<T>()?.ToString();

            if (!string.IsNullOrEmpty(uri))
            {
                visualTree?.AddMeta(name, uri);
            }
        }
    }
}
