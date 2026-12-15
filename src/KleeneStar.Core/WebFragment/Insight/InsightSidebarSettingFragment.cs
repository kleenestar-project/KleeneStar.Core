using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebRestApi;
using System;
using System.Collections.Generic;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebEndpoint;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebUri;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebFragment;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment.Insight
{
    /// <summary>
    /// The cog at the foot of the insight page's sidebar: the settings of the open insight
    /// (edit, clone, permissions, delete), the entries the row menu of the insight overview
    /// offers, so the insight is administered where it is read.
    /// </summary>
    /// <remarks>
    /// Each entry opens the dialog of the overview and is shown only to a caller the dialog
    /// would admit: the insight permission its page demands (<c>RouteAuthorization</c>) and its
    /// endpoint checks, asked through <see cref="ContentAuthorization.MayUseInsight"/>. Without
    /// any entry the cog is not drawn. A dialog that changed the insight reloads the page, which
    /// sends a deleted insight back to the overview.
    /// </remarks>
    [Section<SectionSidebarToolbarPrimary>]
    [Scope<global::KleeneStar.Core.WWW.Insight._insightid_.Index>]
    [Cache]
    public sealed class InsightSidebarSettingFragment : FragmentControlToolbarItemDropdown
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public InsightSidebarSettingFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            Alignment = _ => TypeToolbarItemAlignment.Right;
            Icon = _ => new IconCog();
            Tooltip = _ => "webexpress.webapp:header.setting.label";
        }

        /// <summary>
        /// Renders the cog with the entries the caller may use, nothing when there is none.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree.</param>
        /// <returns>The cog, or <see langword="null"/>.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            // the base checks the fragment's conditions only in the overload without items,
            // which this one bypasses
            var request = renderContext?.Request;

            if (!FragmentContext.Check(request)
                || !Guid.TryParse(request?.GetParameter<InsightIdParameter>()?.Value, out var insightId))
            {
                return null;
            }

            var primary = new List<IControlDropdownItem>();
            var secondary = new List<IControlDropdownItem>();

            Add<global::KleeneStar.Core.WWW.Insight._insightid_.Edit, WebPermissions.InsightUpdatePermission>(
                primary, request, insightId, "webexpress.webapp:edit.label", new IconPen(), TypeModalSize.ExtraLarge);

            if (ContentAuthorization.MayCreateInsight(request))
            {
                Add<global::KleeneStar.Core.WWW.Insight._insightid_.Clone, WebPermissions.InsightClonePermission>(
                    primary, request, insightId, "webexpress.webapp:clone.label", new IconClone(), TypeModalSize.ExtraLarge);
            }

            Add<global::KleeneStar.Core.WWW.Insight._insightid_.Permission, WebPermissions.InsightManageProfilesPermission>(
                primary, request, insightId, "kleenestar.core:insight.permission.label", new IconUserShield(), TypeModalSize.ExtraLarge);
            Add<global::KleeneStar.Core.WWW.Insight._insightid_.Delete, WebPermissions.InsightDeletePermission>(
                secondary, request, insightId, "webexpress.webapp:delete.label", new IconTrash(), TypeModalSize.Default, TypeColorText.Danger);

            if (primary.Count == 0 && secondary.Count == 0)
            {
                return null;
            }

            var items = new List<IControlDropdownItem>
            {
                new ControlDropdownItemHeader()
                {
                    Text = _ => "webexpress.webapp:header.setting.label"
                }
            };

            items.AddRange(primary);

            if (primary.Count > 0 && secondary.Count > 0)
            {
                items.Add(new ControlDropdownItemDivider());
            }

            items.AddRange(secondary);

            return base.Render(renderContext, visualTree, items);
        }

        /// <summary>
        /// Adds the entry that opens a dialog of the insight, when the caller holds the
        /// permission the dialog demands and the dialog has an address.
        /// </summary>
        /// <typeparam name="TPage">The dialog page; its route names the insight.</typeparam>
        /// <typeparam name="TPermission">The insight permission the dialog demands.</typeparam>
        /// <param name="items">The entries to add to.</param>
        /// <param name="request">The request.</param>
        /// <param name="insightId">The open insight.</param>
        /// <param name="text">The i18n key of the entry's label.</param>
        /// <param name="icon">The entry's icon.</param>
        /// <param name="size">The size of the dialog.</param>
        /// <param name="color">The text colour, or <see langword="null"/> for the default.</param>
        private static void Add<TPage, TPermission>(List<IControlDropdownItem> items, IRequest request, Guid insightId, string text, IIcon icon, TypeModalSize size, TypeColorText? color = null)
            where TPage : IEndpoint
        {
            if (!ContentAuthorization.MayUseInsight(insightId, request, typeof(TPermission)))
            {
                return;
            }

            // a link without an address would land on the start page
            var uri = CoreHub.GetUri<TPage>()?.BindParameters(new InsightIdParameter(insightId));

            if (uri is null)
            {
                return;
            }

            var item = new ControlDropdownItemLink()
            {
                Text = _ => text,
                Icon = _ => icon,
                // the data forms do nothing after a submit; here the page shows the insight the
                // dialog changed, so it reloads - a renamed insight shows its new name, a deleted
                // one is no longer opened and the page sends the reader to the overview
                PrimaryAction = _ => new ActionModal("modal-form", uri, size)
                {
                    SuccessAction = TypeModalSuccessAction.Reload
                }
            };

            if (color is { } textColor)
            {
                item.Color = _ => textColor;
            }

            items.Add(item);
        }
    }
}
