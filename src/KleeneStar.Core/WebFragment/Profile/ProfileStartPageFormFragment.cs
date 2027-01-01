using KleeneStar.Core.WebManager;
using WebExpress.WebApp.WebApiControl;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebApp.WebFragment;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebUI.WebControl;

namespace KleeneStar.Core.WebFragment.Profile
{
    /// <summary>
    /// Lets the caller choose the start page.
    /// </summary>
    [Section<SectionContentPrimary>]
    [Scope<global::KleeneStar.Core.WWW.Profile.StartPage>]
    [Cache]
    public sealed class ProfileStartPageFormFragment : FragmentControlDataFormEdit
    {
        /// <summary>
        /// Builds the selection for the signed in account.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public ProfileStartPageFormFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            Add(new ControlDataFormItemInputSelection()
            {
                Name = _ => StartPagePreference.Field,
                Label = _ => "kleenestar.core:profile.startpage.label",
                StickySelection = _ => true,
                ServiceFactory = _ => DataServiceDescriptor.QueryData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Profile.StartPage>().ToString())
            });

            this.DataService<global::KleeneStar.Core.WWW.Api._1_.Profile.Index>();
            ItemId = context => CoreHub.SessionManager.GetCurrentIdentityId(context.Request).ToString();
            SuccessAction = _ => TypeRestFormSuccess.Reload;
        }
    }
}
