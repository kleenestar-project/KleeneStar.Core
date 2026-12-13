using WebExpress.WebApp.WebPage;
using WebExpress.WebApp.WebScope;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebPage;
using WebExpress.WebCore.WebScope;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Workspaces
{
    /// <summary>
    /// Modal host page of the dialog that creates the caller's personal workspace, opened from
    /// the avatar menu (<see cref="WebFragment.PersonalWorkspaceLinkFragment"/>).
    /// </summary>
    /// <remarks>
    /// Only a signed-in caller may open it (<c>RouteAuthorization</c>).
    /// </remarks>
    [WebIcon<IconHouseUser>]
    [Title("kleenestar.core:workspace.personal.create.title")]
    [Scope<IScopeGeneral>]
    public sealed class Personal : IPage<VisualTreeWebApp>, IScope
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Personal()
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
