using KleeneStar.Core.WebParameter;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment.SecurityLevel
{
    /// <summary>
    /// Represents the delete form fragment of a security level.
    /// </summary>
    /// <remarks>
    /// Deleting a level declassifies every object that carried it, which is the one consequence
    /// somebody about to confirm the dialog cannot see from the list they came from. The count
    /// is therefore stated on the dialog.
    /// </remarks>
    [Section<SectionContentPreferences>]
    [Scope<global::KleeneStar.Core.WWW.SecurityLevel._securitylevelid_.Delete>]
    [Cache]
    public sealed class SecurityLevelDeleteFormFragment : HoldDeleteFormFragmentBase
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public SecurityLevelDeleteFormFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            this.DataService<global::KleeneStar.Core.WWW.Api._1_.SecurityLevels.Index>();
            ItemId = renderContext =>
            {
                var securityLevelId = renderContext.Request.GetParameter<SecurityLevelIdParameter>();
                return securityLevelId?.Value?.ToString();
            };
        }

        /// <summary>
        /// Renders the control as an HTML node.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <returns>An HTML node representing the rendered control.</returns>
        public override IHtmlNode Render(IRenderControlFormContext renderContext, IVisualTreeControl visualTree)
        {
            return base.Render(renderContext, visualTree);
        }
    }
}
