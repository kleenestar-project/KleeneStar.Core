using WebExpress.WebApp.WebPage;
using WebExpress.WebApp.WebScope;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebPage;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Approvals._approvalid_
{
    /// <summary>
    /// Shows an approval beside the list of the workspace's approvals: the content of its page
    /// (<see cref="Index"/>) and a button opening that page.
    /// </summary>
    /// <remarks>
    /// An approval is reached through its object: whoever cannot read the object is told that there
    /// is no such approval.
    /// </remarks>
    [WebIcon<IconStamp>]
    [Title("kleenestar.core:approval.title")]
    [Scope<IScopeGeneral>]
    public sealed class Preview : IPage<VisualTreeWebApp>, IScopeGeneral
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Preview()
        {
        }

        /// <summary>
        /// Processing of the resource.
        /// </summary>
        /// <param name="renderContext">The context for rendering the page.</param>
        /// <param name="visualTree">The visual tree of the web application.</param>
        public void Process(IRenderContext renderContext, VisualTreeWebApp visualTree)
        {
            Index.Show(renderContext, visualTree, true);
        }
    }
}
