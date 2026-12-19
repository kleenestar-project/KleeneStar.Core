using System;
using System.Collections.Generic;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebFragment;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment.Landing
{
    /// <summary>
    /// Shared body of the four entry-path pages of the start page - my issues, the
    /// organization's issues, what was shared with me, what I am watching: a one-line summary of
    /// the caller's slice beside a search box, the slice as a data list, and a pager beneath it;
    /// or the empty state explaining how the slice fills.
    /// </summary>
    /// <remarks>
    /// The list is WebExpress's <see cref="ControlDataList"/> bound to the framework's search
    /// box and pager (<see cref="BindSearch"/>, <see cref="BindPaging"/>); it reads its pages from
    /// the slice's endpoint (<see cref="WebRestApi.RestApiLandingScope"/>) and draws every item
    /// through the row template the endpoint names, so a row keeps the shape of the landing
    /// page's rows. The page address itself never carries a query.
    /// <para>
    /// The summary and the empty state describe the whole slice and are decided here. The
    /// fragment is cached and shared between requests, so its controls are built per render.
    /// </para>
    /// </remarks>
    /// <typeparam name="TEndpoint">The endpoint answering the pages of the slice.</typeparam>
    public abstract class LandingScopeListFragment<TEndpoint> : FragmentControlPanel
        where TEndpoint : WebRestApi.RestApiLandingScope
    {
        /// <summary>
        /// Gets the slice the page lists.
        /// </summary>
        protected abstract LandingSlice Slice { get; }

        /// <summary>
        /// Gets the resource key of the message shown while the slice is empty.
        /// </summary>
        protected abstract string EmptyMessage { get; }

        /// <summary>
        /// Gets the icon of the empty state.
        /// </summary>
        protected abstract IIcon EmptyIcon { get; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The fragment context.</param>
        protected LandingScopeListFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
        }

        /// <summary>
        /// Renders the slice. Returns <c>null</c> when the fragment's render conditions
        /// exclude it.
        /// </summary>
        /// <param name="renderContext">The render context.</param>
        /// <param name="visualTree">The visual tree.</param>
        /// <returns>The HTML node, or <c>null</c>.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            if (!FragmentContext.Conditions.Check(renderContext?.Request))
            {
                return null;
            }

            var slice = Slice;
            var key = slice.Key;
            var identityId = CoreHub.SessionManager.GetCurrentIdentityId(renderContext?.Request);
            var total = slice.Count(identityId);

            if (total == 0)
            {
                return new ControlEmptyState("landing-" + key + "-empty")
                {
                    Icon = _ => EmptyIcon,
                    Message = _ => EmptyMessage
                }
                    .Render(renderContext, visualTree);
            }

            var searchId = "landing-" + key + "-search";
            var pagerId = "landing-" + key + "-pager";

            var parts = new List<string>
            {
                total == 1
                    ? I18N.Translate(renderContext, "kleenestar.core:landing.scope.summary.one")
                    : LandingHtml.Count(renderContext, "kleenestar.core:landing.scope.summary.many", total)
            };

            parts.AddRange(slice.Summarize(identityId, renderContext) ?? []);

            var summary = LandingHtml.Join([.. parts]);
            var head = new ControlPanel("landing-" + key + "-head") { Classes = ["ks-scope-head"] };

            head.Add(new ControlText
            {
                Text = _ => summary,
                Format = _ => TypeFormatText.Paragraph,
                Classes = ["ks-scope-summary"]
            });

            head.Add(new ControlSearch(searchId)
            {
                Icon = _ => new IconMagnifyingGlass(),
                Placeholder = context => I18N.Translate(context, "kleenestar.core:landing.scope.search.placeholder"),
                Classes = ["ks-scope-search"]
            });

            var list = new ControlDataList("landing-" + key + "-list")
            {
                Layout = _ => TypeLayoutList.Simple
            }
                .DataService<TEndpoint>()
                .State(state => state.PageSize(LandingSlice.PageSize));

            list.Bind = _ => new Binding()
                .Add(new BindSearch() { Source = searchId })
                .Add(new BindPaging() { Source = pagerId });

            var page = new ControlPanel("landing-" + key) { Classes = ["ks-scope"] };

            page.Add(head);
            page.Add(list);
            page.Add(new ControlPagination(pagerId)
            {
                Size = _ => TypeSizePagination.Small,
                Classes = ["ks-scope-pager"]
            });

            return page.Render(renderContext, visualTree);
        }
    }
}
