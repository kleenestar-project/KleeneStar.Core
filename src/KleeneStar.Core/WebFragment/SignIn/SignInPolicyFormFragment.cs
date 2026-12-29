using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebFragment;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebUI.WebControl;

namespace KleeneStar.Core.WebFragment.SignIn
{
    /// <summary>
    /// The form in which an administrator decides whether every internal account needs a second
    /// factor.
    /// </summary>
    [Section<SectionContentPrimary>]
    [Scope<global::KleeneStar.Core.WWW.Settings.SignIn>]
    [Cache]
    public sealed class SignInPolicyFormFragment : FragmentControlDataFormEdit
    {
        /// <summary>
        /// Gets the switch that demands a second factor.
        /// </summary>
        public ControlFormItemInputCheck SecondFactorRequired { get; } = new()
        {
            Name = _ => nameof(Model.Entities.SignInPolicy.SecondFactorRequired),
            Label = _ => "kleenestar.core:setting.signin.secondfactor.label",
            Help = _ => "kleenestar.core:setting.signin.secondfactor.help",
            Layout = _ => TypeLayoutCheck.Switch
        };

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context in which this fragment is executed.</param>
        public SignInPolicyFormFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            Add(SecondFactorRequired);

            this.DataService<global::KleeneStar.Core.WWW.Api._1_.SignInPolicy.Index>();

            ItemId = _ => Model.Entities.SignInPolicy.SingletonId.ToString();
        }
    }
}
