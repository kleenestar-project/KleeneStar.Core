using KleeneStar.Core.WebRestApi;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebFragment;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment.Insight
{
    /// <summary>
    /// Lists the category filters of the insight overview and provides their reset action.
    /// </summary>
    [Section<SectionSidebarPreferences>]
    [Scope<global::KleeneStar.Core.WWW.Insights.Index>]
    [Cache]
    public sealed class InsightQuickFilterAllFragment : FragmentControlSidebarItemLink
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">
        /// The context associated with the fragment, providing necessary data and services for its operation. 
        /// Cannot be null.
        /// </param>
        public InsightQuickFilterAllFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
        }

        /// <summary>
        /// Renders the reset action and a mutually exclusive link for each category in use.
        /// </summary>
        /// <param name="renderContext">The context of the overview request.</param>
        /// <param name="visualTree">The visual tree of the overview.</param>
        /// <returns>The category actions, or null when the fragment is unavailable.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            if (!FragmentContext.Check(renderContext?.Request))
            {
                return null;
            }

            var all = new ControlSidebarItemLink("insight-cat-all")
            {
                Text = _ => "kleenestar.core:insight.quickfilter.all.label",
                PrimaryAction = _ => new ActionFilterReset()
                {
                    Exclusive = true,
                    Group = InsightCategoryFilter.Group
                }
            };
            var nodes = new HtmlList(all.Render(renderContext, visualTree));

            foreach (var category in InsightCategoryFilter.GetCategories())
            {
                var link = new ControlSidebarItemLink(InsightCategoryFilter.ToFilterId(category.Id))
                {
                    Text = _ => category.Name,
                    PrimaryAction = _ => new ActionFilter()
                    {
                        Exclusive = true,
                        Group = InsightCategoryFilter.Group
                    }
                };

                nodes.Add(link.Render(renderContext, visualTree));
            }

            return nodes;
        }
    }
}
