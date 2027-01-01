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
    /// Displays the delivery preferences for in-app notifications and email.
    /// </summary>
    [Title("kleenestar.core:profile.notifications.title")]
    [WebIcon<IconBell>]
    [Scope<IScopeGeneral>]
    public sealed class Notifications : IPage<VisualTreeWebApp>, IScopeGeneral
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Notifications()
        {
        }

        /// <summary>
        /// Processing of the resource.
        /// </summary>
        /// <param name="renderContext">The context for rendering the page.</param>
        /// <param name="visualTree">The visual tree of the web application.</param>
        public void Process(IRenderContext renderContext, VisualTreeWebApp visualTree)
        {
            visualTree.Content.MainPanel.Headline.Title = I18N.Translate(renderContext, "kleenestar.core:profile.notifications.title");

            visualTree.Content.MainPanel.AddPrimary(new ControlText()
            {
                Text = _ => I18N.Translate(renderContext, CoreHub.NotificationMailManager.IsAvailable
                    ? "kleenestar.core:profile.notifications.description"
                    : "kleenestar.core:profile.notifications.description.inapp"),
                Margin = _ => new PropertySpacingMargin(PropertySpacing.Space.Two)
            });

            visualTree.Content.MainPanel.Headline.AddSecondary(new ControlButtonLink("profile-notifications-open")
            {
                Text = _ => "kleenestar.core:profile.notifications.open",
                Tooltip = _ => "kleenestar.core:profile.notifications.open",
                Icon = _ => new IconArrowUpRightFromSquare(),
                Uri = _ => CoreHub.GetUri<global::KleeneStar.Core.WWW.Notifications.Index>(),
                Outline = _ => true,
                Size = _ => TypeSizeButton.Small
            });
        }
    }
}
