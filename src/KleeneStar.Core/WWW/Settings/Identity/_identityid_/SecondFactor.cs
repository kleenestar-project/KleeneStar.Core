using WebExpress.WebApp.WebPage;
using WebExpress.WebApp.WebScope;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebPage;
using WebExpress.WebCore.WebScope;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Settings.Identity._identityid_
{
    /// <summary>
    /// The dialog in which an administrator removes the second factor of an account whose owner
    /// lost it.
    /// </summary>
    [WebIcon<IconShieldHalved>]
    [Title("kleenestar.core:setting.identity.secondfactor.title")]
    [Scope<IScopeGeneral>]
    public sealed class SecondFactor : IPage<VisualTreeWebApp>, IScope
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public SecondFactor()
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
