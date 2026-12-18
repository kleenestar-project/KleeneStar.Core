using KleeneStar.Core.WebParameter;
using WebExpress.WebApp.WebApiControl;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebFragment;
using WebExpress.WebApp.WebSection;
using WebExpress.WebApp.WebData;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment.SavedSearch
{
    /// <summary>
    /// Represents the edit form fragment for a saved search (rename, change query,
    /// mark/unmark as favorite).
    /// </summary>
    [Section<SectionContentPreferences>]
    [Scope<global::KleeneStar.Core.WWW.SavedSearch._savedsearchid_.Edit>]
    [Cache]
    public sealed class SavedSearchEditFormFragment : FragmentControlDataFormEdit
    {
        /// <summary>
        /// Gets the input control for the saved-search name.
        /// </summary>
        public ControlFormItemInputText SavedSearchName { get; } = new()
        {
            Name = _ => nameof(Model.Entities.SavedSearch.Name),
            Label = _ => "kleenestar.core:search.saved.name.label",
            Placeholder = _ => "kleenestar.core:search.saved.name.placeholder",
            Help = _ => "kleenestar.core:search.saved.name.help",
            Required = _ => true
        };

        /// <summary>
        /// Gets the editor for the query: the WQL prompt of the search page, with its
        /// highlighting, completion and syntax check against the object model.
        /// </summary>
        public ControlDataWqlPrompt Query { get; } = SavedSearchFormItems.BuildQuery("savedsearch-edit-query");

        /// <summary>
        /// Gets the input control for the optional description, written in the prose editor.
        /// </summary>
        public ControlFormItemInputText Description { get; } = SavedSearchFormItems.BuildDescription();

        /// <summary>
        /// Gets the checkbox control for the favorite flag.
        /// </summary>
        public ControlFormItemInputCheck Favorite { get; } = new()
        {
            Name = _ => nameof(Model.Entities.SavedSearch.Favorite),
            Label = _ => "kleenestar.core:search.saved.favorite.label",
            Help = _ => "kleenestar.core:search.saved.favorite.help",
            Layout = _ => TypeLayoutCheck.Switch
        };

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public SavedSearchEditFormFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            Add(SavedSearchName);
            Add(SavedSearchFormItems.BuildQueryPanel(Query));
            Add(Description);
            Add(Favorite);

            // The form loads and submits the saved search through the endpoint;
            // opened from the search page running it, the address names the
            // expression on screen, which the endpoint loads in place of the stored
            // query. ItemId addresses the row in the body.
            ServiceFactory = renderContext => DataServiceDescriptor.FormData(SavedSearchFormItems.ResolveService(renderContext));

            ItemId = renderContext =>
            {
                var savedSearchId = renderContext.Request.GetParameter<SavedSearchIdParameter>();
                return savedSearchId?.Value?.ToString();
            };
        }

        /// <summary>
        /// Renders the control as an HTML node.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <returns>An HTML node representing the rendered control.</returns>
        public override IHtmlNode Render(IRenderControlFormContext renderContext, IVisualTreeControl visualTree)
        {
            var param = renderContext.Request.GetParameter<SavedSearchIdParameter>();

            return base.Render(renderContext, visualTree);
        }
    }
}