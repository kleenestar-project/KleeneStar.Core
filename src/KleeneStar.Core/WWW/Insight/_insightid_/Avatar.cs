using WebExpress.WebApp.WebPage;
using WebExpress.WebApp.WebScope;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebPage;
using WebExpress.WebCore.WebScope;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Insight._insightid_
{
    /// <summary>
    /// Hosts the dialog for changing the picture of an insight.
    /// </summary>
    [WebIcon<IconPen>]
    [Title("kleenestar.core:insight.avatar.title")]
    [Scope<IScopeGeneral>]
    public sealed class Avatar : IPage<VisualTreeWebApp>, IScope
    {
        /// <summary>
        /// Lets the page guard authorize the request and the avatar fragment render the form.
        /// </summary>
        /// <param name="renderContext">The context of the dialog request.</param>
        /// <param name="visualTree">The visual tree of the dialog.</param>
        public void Process(IRenderContext renderContext, VisualTreeWebApp visualTree)
        {
        }
    }
}
