using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebPermission;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebIndex.Queries;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebFragment;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment.Insight
{
    /// <summary>
    /// Displays the open insight and provides navigation to the reader's own insights and to the
    /// insights the reader marked as favorites.
    /// </summary>
    /// <remarks>
    /// Both groups hold active insights the reader may see only. An own insight the reader also
    /// favorite is listed once, among the own ones; a group without insights is left out with its
    /// heading. The open insight is always listed and marked: when it is in neither group it
    /// stands above them without a heading. A reader with neither own nor favorite insights - on
    /// an installation older than the recorded creator every reader at first - gets the whole
    /// list under one heading instead, so the sidebar never stops leading to the other insights.
    /// </remarks>
    [Section<SectionSidebarPrimary>]
    [Scope<global::KleeneStar.Core.WWW.Insight._insightid_.Index>]
    [Cache]
    public sealed class InsightSidebarFilterFragment : FragmentControlSidebarItemLink
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">
        /// The context associated with the fragment, providing necessary data and services for its
        /// operation. Cannot be null.
        /// </param>
        public InsightSidebarFilterFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
        }

        /// <summary>
        /// Renders the header, avatar and links from the same permission filtered list.
        /// </summary>
        /// <param name="renderContext">The context of the current request.</param>
        /// <param name="visualTree">The visual tree of the insight page.</param>
        /// <returns>The sidebar items, or null when the requested insight is unavailable.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            var request = renderContext?.Request;

            if (!FragmentContext.Check(request)
                || !Guid.TryParse(request?.GetParameter<InsightIdParameter>()?.Value, out var currentId))
            {
                return null;
            }

            var insights = GetListed();
            var current = insights.FirstOrDefault(x => x.Id == currentId);

            if (current is null)
            {
                return null;
            }

            var avatar = ContentAuthorization.MayUseInsight(currentId, request, typeof(WebPermissions.InsightUpdatePermission))
                ? CoreHub.GetUri<global::KleeneStar.Core.WWW.Insight._insightid_.Avatar>()?
                    .BindParameters(new InsightIdParameter(currentId))
                : null;
            var header = new ControlSidebarItemHeader("insight-name")
            {
                Text = _ => current.Name
            };
            var icon = new ControlSidebarItemIcon("insight-icon")
            {
                Icon = _ => GetIcon(current),
                IconEdit = _ => avatar is not null,
                PrimaryAction = _ => avatar is null ? null : new ActionModal("modal-form", avatar)
            };
            var nodes = new HtmlList
            (
                header.Render(renderContext, visualTree),
                icon.Render(renderContext, visualTree)
            );

            var identityId = CoreHub.SessionManager?.GetCurrentIdentityId(request) ?? Guid.Empty;

            foreach (var (id, heading, members) in GetSections(insights, identityId, currentId))
            {
                AddGroup(nodes, id, heading, members, currentId, renderContext, visualTree);
            }

            return nodes;
        }

        /// <summary>
        /// Arranges the listed insights into the sections of the sidebar: the open insight when it
        /// is in no group, the reader's own, the favorites - or, when the reader has neither,
        /// all of them.
        /// </summary>
        /// <param name="insights">The active insights the reader may see, in order.</param>
        /// <param name="identityId">The reader; <see cref="Guid.Empty"/> has neither group.</param>
        /// <param name="currentId">The identifier of the open insight.</param>
        /// <returns>The sections, each with its id, its heading key (null for none) and its insights.</returns>
        internal static IReadOnlyList<(string Id, string Heading, IReadOnlyList<Model.Entities.Insight> Insights)> GetSections(IReadOnlyList<Model.Entities.Insight> insights, Guid identityId, Guid currentId)
        {
            var (mine, favorites) = GetGroups(insights, identityId);

            if (mine.Count == 0 && favorites.Count == 0)
            {
                return [("insight-all", "kleenestar.core:insight.sidebar.all.heading", insights)];
            }

            var sections = new List<(string, string, IReadOnlyList<Model.Entities.Insight>)>();
            var current = insights.FirstOrDefault(x => x.Id == currentId);

            if (current is not null && !mine.Any(x => x.Id == currentId) && !favorites.Any(x => x.Id == currentId))
            {
                sections.Add(("insight-open", null, [current]));
            }

            sections.Add(("insight-mine", "kleenestar.core:insight.sidebar.mine.heading", mine));
            sections.Add(("insight-favorites", "kleenestar.core:insight.sidebar.favorites.heading", favorites));

            return sections;
        }

        /// <summary>
        /// Adds the heading and the links of one group, nothing for a group without insights.
        /// </summary>
        /// <param name="nodes">The sidebar items to add to.</param>
        /// <param name="id">The id of the group; prefixes its items' ids.</param>
        /// <param name="heading">The i18n key of the group's heading, or null for none.</param>
        /// <param name="insights">The insights of the group.</param>
        /// <param name="currentId">The identifier of the open insight.</param>
        /// <param name="renderContext">The context of the current request.</param>
        /// <param name="visualTree">The visual tree of the insight page.</param>
        private static void AddGroup(HtmlList nodes, string id, string heading, IReadOnlyList<Model.Entities.Insight> insights, Guid currentId, IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            if (insights.Count == 0)
            {
                return;
            }

            if (heading is not null)
            {
                nodes.Add(new ControlSidebarItemHeader($"{id}-header")
                {
                    Text = _ => heading
                }
                    .Render(renderContext, visualTree));
            }

            foreach (var insight in insights)
            {
                var uri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Insight._insightid_.Index>()?
                    .BindParameters(new InsightIdParameter(insight.Id));
                var link = new ControlSidebarItemLink($"{id}-{insight.Id}")
                {
                    Text = _ => insight.Name,
                    Tooltip = _ => insight.Name,
                    Icon = _ => GetIcon(insight),
                    Mode = _ => TypeSidebarMode.Icon,
                    Uri = _ => uri,
                    Active = _ => insight.Id == currentId ? TypeActive.Active : TypeActive.None
                };

                nodes.Add(link.Render(renderContext, visualTree));
            }
        }

        /// <summary>
        /// Resolves the stored picture or the insight symbol for a record without a picture.
        /// </summary>
        /// <param name="insight">The insight to display.</param>
        /// <returns>The icon for the header or link.</returns>
        private static IIcon GetIcon(Model.Entities.Insight insight)
        {
            return insight.Icon?.Uri is null ? new IconChartPie() : insight.Icon;
        }

        /// <summary>
        /// Splits the listed insights into the reader's own and the ones the reader marked as favorites,
        /// keeping their order; an own favorite insight is among the own ones only.
        /// </summary>
        /// <param name="insights">The active insights the reader may see, in order.</param>
        /// <param name="identityId">The reader; <see cref="Guid.Empty"/> has neither group.</param>
        /// <returns>The own and the favorite insights.</returns>
        internal static (IReadOnlyList<Model.Entities.Insight> Mine, IReadOnlyList<Model.Entities.Insight> Favorites) GetGroups(IReadOnlyList<Model.Entities.Insight> insights, Guid identityId)
        {
            if (identityId == Guid.Empty)
            {
                return ([], []);
            }

            var favoriteIds = CoreHub.InsightManager.GetFavoriteInsightIds(identityId);
            var mine = insights.Where(x => x.CreatorId == identityId).ToList();
            var favorites = insights.Where(x => x.CreatorId != identityId && favoriteIds.Contains(x.Id)).ToList();

            return (mine, favorites);
        }

        /// <summary>
        /// Returns the active insights the caller may read in alphabetical order.
        /// </summary>
        /// <returns>The insights to list.</returns>
        internal static IReadOnlyList<Model.Entities.Insight> GetListed()
        {
            var query = new Query<Model.Entities.Insight>().Where(x => x.State == InsightState.Active);

            return [.. CoreHub.InsightManager.GetInsightSummaries(ContentVisibility.Restrict(query))
                .OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)];
        }
    }
}
