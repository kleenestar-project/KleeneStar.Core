using WebExpress.WebApp.WebPage;
using WebExpress.WebApp.WebScope;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebPage;
using WebExpress.WebCore.WebScope;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.HierarchyPaths
{
    /// <summary>
    /// The dialog managing the hierarchy paths the caller defined for a view: the paths on the
    /// master side, the selected one - or a new one - on the detail side.
    /// </summary>
    /// <remarks>
    /// The chip opens it with <c>?view=&amp;context=</c> and appends the path to show as
    /// <c>id</c>; <c>id=new</c> creates a path under a placeholder name and opens it. The detail
    /// side loads <see cref="Edit"/>, so a path is saved through the same form either way.
    /// </remarks>
    [WebIcon<IconSitemap>]
    [Title("kleenestar.core:hierarchypath.manage.title")]
    [Scope<IScopeGeneral>]
    public sealed class Index : IPage<VisualTreeWebApp>, IScope
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Index()
        {
        }

        /// <summary>
        /// Processes the page; the manage fragment does the work.
        /// </summary>
        /// <param name="renderContext">The render context.</param>
        /// <param name="visualTree">The visual tree.</param>
        public void Process(IRenderContext renderContext, VisualTreeWebApp visualTree)
        {
        }
    }
}
