using KleeneStar.Core.WebParameter;
using WebExpress.WebApp.WebApiControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebApp.WebFragment;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;

namespace KleeneStar.Core.WebFragment.SavedSearch
{
    /// <summary>
    /// Represents the share form fragment for a saved search: the two fields <i>View</i> and
    /// <i>Edit</i> (<see cref="WebControl.ShareSelection"/>), opened from the "…" menu beside the
    /// search while it runs. It submits the two lists alone, so name, query and description stay
    /// as they are; the endpoint stores them only when the owner saves.
    /// </summary>
    [Section<SectionContentPreferences>]
    [Scope<global::KleeneStar.Core.WWW.SavedSearch._savedsearchid_.Share>]
    [Cache]
    public sealed class SavedSearchShareFormFragment : FragmentControlDataFormEdit
    {
        /// <summary>
        /// Gets the choice of the accounts and groups the saved search is shared with for viewing.
        /// </summary>
        public ControlDataFormItemInputSelection ShareView { get; } = SavedSearchFormItems.BuildShareView();

        /// <summary>
        /// Gets the choice of the accounts and groups the saved search is shared with for editing.
        /// </summary>
        public ControlDataFormItemInputSelection ShareEdit { get; } = SavedSearchFormItems.BuildShareEdit();

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public SavedSearchShareFormFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            Add(ShareView, ShareEdit);

            // the lists are read from and written to the saved-search endpoint; the expression
            // on screen does not matter here, so the address carries none
            ServiceFactory = _ => DataServiceDescriptor.FormData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.SavedSearches.Index>()?.ToString());

            ItemId = renderContext => renderContext.Request.GetParameter<SavedSearchIdParameter>()?.Value?.ToString();
        }
    }
}
