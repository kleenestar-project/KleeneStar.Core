using WebExpress.WebApp.WebPage;
using WebExpress.WebApp.WebScope;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebPage;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Profile
{
    /// <summary>
    /// Offers the caller a download of their own profile data.
    /// </summary>
    [Title("kleenestar.core:profile.data.title")]
    [WebIcon<IconDatabase>]
    [Scope<IScopeGeneral>]
    public sealed class Data : IPage<VisualTreeWebApp>, IScopeGeneral
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Data()
        {
        }

        /// <summary>
        /// Processing of the resource.
        /// </summary>
        /// <param name="renderContext">The context for rendering the page.</param>
        /// <param name="visualTree">The visual tree of the web application.</param>
        public void Process(IRenderContext renderContext, VisualTreeWebApp visualTree)
        {
            visualTree.Content.MainPanel.Headline.Title = I18N.Translate(renderContext, "kleenestar.core:profile.data.title");

            visualTree.Content.MainPanel.AddPrimary(new ControlText()
            {
                Text = _ => I18N.Translate(renderContext, "kleenestar.core:profile.data.description"),
                Margin = _ => new PropertySpacingMargin(PropertySpacing.Space.Two)
            });

            visualTree.Content.MainPanel.Headline.AddSecondary(new ControlButtonLink("profile-data-export")
            {
                Text = _ => "kleenestar.core:profile.data.export.label",
                Tooltip = _ => "kleenestar.core:profile.data.export.label",
                Icon = _ => new IconDownload(),
                Uri = _ => CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Profile.Export>(),
                Outline = _ => true,
                Size = _ => TypeSizeButton.Small
            });
        }
    }
}
