using KleeneStar.Core.WebManager;
using System;
using WebExpress.WebApp.WebScope;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebFragment;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment
{
    /// <summary>
    /// The first entry of the avatar menu: the caller's personal workspace, or the offer to
    /// create it (<see cref="PersonalWorkspaces"/>).
    /// </summary>
    /// <remarks>
    /// It sits in <see cref="SectionAppAvatarPreferences"/>, the section the avatar menu draws
    /// first. Without a personal workspace the entry opens the dialog
    /// <see cref="global::KleeneStar.Core.WWW.Workspaces.Personal"/>, which creates it and
    /// follows it.
    /// </remarks>
    [Section<SectionAppAvatarPreferences>]
    [Scope<IScopeGeneral>]
    [Scope<IScopeAdmin>]
    [Condition<global::WebExpress.WebApp.WebCondition.ConditionLogin>]
    [Cache]
    public sealed class PersonalWorkspaceLinkFragment : FragmentControlDropdownItemLink
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context in which the fragment is used.</param>
        public PersonalWorkspaceLinkFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            Icon = _ => new IconHouseUser();

            Text = renderContext => Workspace(renderContext) is null
                ? "kleenestar.core:workspace.personal.create.label"
                : "kleenestar.core:workspace.personal.label";

            Uri = renderContext => Workspace(renderContext) is { } workspace
                ? PersonalWorkspaces.UriOf(workspace)
                : null;

            PrimaryAction = renderContext => Workspace(renderContext) is null
                ? new ActionModal("modal-form", CoreHub.GetUri<global::KleeneStar.Core.WWW.Workspaces.Personal>(), TypeModalSize.Default)
                : null;
        }

        /// <summary>
        /// Convert the control to HTML.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <returns>An HTML node representing the rendered control, or null for a visitor.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            if (!FragmentContext.Conditions.Check(renderContext?.Request)
                || CoreHub.SessionManager.GetCurrentIdentityId(renderContext?.Request) == Guid.Empty)
            {
                return null;
            }

            return base.Render(renderContext, visualTree);
        }

        /// <summary>
        /// Returns the personal workspace of the caller.
        /// </summary>
        /// <param name="renderContext">The context naming the request.</param>
        /// <returns>The workspace, or null when the caller has none.</returns>
        private static Model.Entities.Workspace Workspace(IRenderControlContext renderContext)
        {
            return PersonalWorkspaces.Of(CoreHub.SessionManager.GetCurrentIdentityId(renderContext?.Request));
        }
    }
}
