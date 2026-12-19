using WebExpress.WebApp.WebPage;
using WebExpress.WebApp.WebScope;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebPage;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Organization
{
    /// <summary>
    /// "Organization issues" - every issue of the organization the calling identity may read,
    /// across workspaces, newest change first. The second of the entry paths the start page names.
    /// </summary>
    /// <remarks>
    /// The page contributes the headline and the introduction; the list itself is rendered
    /// by <see cref="WebFragment.Landing.LandingOrganizationListFragment"/>. Readability is the
    /// object manager's: security levels narrow the list as they narrow every other one.
    /// </remarks>
    [WebIcon<IconBuilding>]
    [Title("kleenestar.core:landing.organization.title")]
    [Scope<IScopeGeneral>]
    public sealed class Index : IPage<VisualTreeWebApp>, IScopeGeneral
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Index()
        {
        }

        /// <summary>
        /// Processing of the resource.
        /// </summary>
        /// <param name="renderContext">The context for rendering the page.</param>
        /// <param name="visualTree">The visual tree of the web application.</param>
        public void Process(IRenderContext renderContext, VisualTreeWebApp visualTree)
        {
            visualTree.Content.MainPanel.Headline.Title = "kleenestar.core:landing.organization.title";

            visualTree.Content.MainPanel.AddPrimary(new ControlText("landing-organization-description")
            {
                Text = _ => "kleenestar.core:landing.organization.description",
                TextColor = _ => new PropertyColorText(TypeColorText.Secondary),
                Format = _ => TypeFormatText.Paragraph,
                Margin = _ => new PropertySpacingMargin(PropertySpacing.Space.None, PropertySpacing.Space.None, PropertySpacing.Space.None, PropertySpacing.Space.Three)
            });
        }
    }
}
