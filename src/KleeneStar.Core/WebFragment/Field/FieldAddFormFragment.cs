using KleeneStar.Core.WebControl;
using WebExpress.WebApp.WebApiControl;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebFragment;
using WebExpress.WebApp.WebSection;
using WebExpress.WebApp.WebData;
using KleeneStar.Core.WebParameter;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment.Field
{
    /// <summary>
    /// Provides the wizard for creating a field and its configuration.
    /// </summary>
    [Title("kleenestar.core:field.add.title")]
    [Section<SectionContentPreferences>]
    [Scope<global::KleeneStar.Core.WWW.Fields._classid_.Add>]
    [Cache]
    public sealed class FieldAddFormFragment : FieldWizardFragmentBase
    {
        /// <summary>
        /// Initializes the field wizard.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public FieldAddFormFragment(IFragmentContext fragmentContext) : base(fragmentContext)
        {
            Mode = _ => TypeRestFormMode.Add;
            FinishLabel = _ => "kleenestar.core:field.wizard.finish.add";
        }
    }
}
