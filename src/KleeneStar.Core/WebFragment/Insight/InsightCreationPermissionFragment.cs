using KleeneStar.Core.WebRestApi;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebFragment;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment.Insight
{
    /// <summary>
    /// The section of the application settings page that says which groups may create insights.
    /// </summary>
    /// <remarks>
    /// It stands below the application form and is drawn for the installation's administrators
    /// only (<see cref="ContentAuthorization.MayAdministerInsightCreation"/>), the rule its
    /// endpoints apply as well.
    /// </remarks>
    [Section<SectionContentSecondary>]
    [Scope<global::KleeneStar.Core.WWW.Settings.Branding>]
    [Cache]
    public sealed class InsightCreationPermissionFragment : FragmentControlDataPermission
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public InsightCreationPermissionFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            Title = _ => "kleenestar.core:insight.creation.permission.title";

            this.DataService<global::KleeneStar.Core.WWW.Api._1_.Insights.Permission>();
            this.GroupsService<global::KleeneStar.Core.WWW.Api._1_.Insights.PermissionGroups>();
            this.PoliciesService<global::KleeneStar.Core.WWW.Api._1_.Insights.PermissionPolicies>();
        }

        /// <summary>
        /// Renders the section for an administrator, nothing for anybody else.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree of the settings page.</param>
        /// <returns>The section, or <see langword="null"/>.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            return ContentAuthorization.MayAdministerInsightCreation(renderContext?.Request)
                ? base.Render(renderContext, visualTree)
                : null;
        }
    }
}
