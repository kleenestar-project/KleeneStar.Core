using KleeneStar.Core.WebParameter;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebFragment;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebUI.WebControl;

namespace KleeneStar.Core.WebFragment.Insight
{
    /// <summary>
    /// Edits the picture of the insight identified by the dialog route.
    /// </summary>
    [Section<SectionContentPreferences>]
    [Scope<global::KleeneStar.Core.WWW.Insight._insightid_.Avatar>]
    [Cache]
    public sealed class InsightAvatarFormFragment : FragmentControlDataFormEdit
    {
        /// <summary>
        /// Binds the picture input to the existing insight service.
        /// </summary>
        /// <param name="fragmentContext">The context of the form fragment.</param>
        public InsightAvatarFormFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            // like the workspace picture: the avatar input alone, removing the picture in it
            // restores the generated icon
            Add(new ControlFormItemInputAvatar()
            {
                Name = _ => nameof(Model.Entities.Insight.Icon)
            });

            this.DataService<global::KleeneStar.Core.WWW.Api._1_.Insights.Index>();
            SuccessAction = _ => TypeRestFormSuccess.Reload;
            ItemId = context => context.Request.GetParameter<InsightIdParameter>()?.Value;
        }
    }
}
