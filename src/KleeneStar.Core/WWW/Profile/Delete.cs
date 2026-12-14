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
    /// Explains how to request account closure through account administration.
    /// </summary>
    [Title("kleenestar.core:profile.delete.title")]
    [WebIcon<IconTrashCan>]
    [Scope<IScopeGeneral>]
    public sealed class Delete : IPage<VisualTreeWebApp>, IScopeGeneral
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Delete()
        {
        }

        /// <summary>
        /// Processing of the resource.
        /// </summary>
        /// <param name="renderContext">The context for rendering the page.</param>
        /// <param name="visualTree">The visual tree of the web application.</param>
        public void Process(IRenderContext renderContext, VisualTreeWebApp visualTree)
        {
            visualTree.Content.MainPanel.Headline.Title = I18N.Translate(renderContext, "kleenestar.core:profile.delete.title");

            visualTree.Content.MainPanel.AddPrimary(new ControlText()
            {
                Text = _ => I18N.Translate(renderContext, "kleenestar.core:profile.delete.description"),
                Margin = _ => new PropertySpacingMargin(PropertySpacing.Space.Two)
            });

            visualTree.Content.MainPanel.Headline.AddSecondary(new ControlButtonLink("profile-delete-data")
            {
                Text = _ => "kleenestar.core:profile.data.title",
                Tooltip = _ => "kleenestar.core:profile.data.title",
                Icon = _ => new IconArrowUpRightFromSquare(),
                Uri = _ => CoreHub.GetUri<global::KleeneStar.Core.WWW.Profile.Data>(),
                Outline = _ => true,
                Size = _ => TypeSizeButton.Small
            });

            visualTree.Content.MainPanel.Headline.AddSecondary(new ControlButtonLink("profile-delete-sessions")
            {
                Text = _ => "kleenestar.core:profile.sessions.title",
                Tooltip = _ => "kleenestar.core:profile.sessions.title",
                Icon = _ => new IconArrowUpRightFromSquare(),
                Uri = _ => CoreHub.GetUri<global::KleeneStar.Core.WWW.Profile.Sessions.Index>(),
                Outline = _ => true,
                Size = _ => TypeSizeButton.Small
            });
        }
    }
}
