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
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment.Field
{
    /// <summary>
    /// Provides the wizard for editing a field and its configuration.
    /// </summary>
    [Title("kleenestar.core:field.edit.title")]
    [Section<SectionContentPreferences>]
    [Scope<global::KleeneStar.Core.WWW.Field._fieldid_.Edit>]
    [Scope<global::KleeneStar.Core.WWW.Field._fieldid_.Configure>]
    [Cache]
    public sealed class FieldEditFormFragment : FieldWizardFragmentBase
    {
        /// <summary>
        /// Initializes the field wizard.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public FieldEditFormFragment(IFragmentContext fragmentContext) : base(fragmentContext)
        {
            Mode = _ => TypeRestFormMode.Edit;
            FinishLabel = _ => "kleenestar.core:field.wizard.finish.edit";
            FinishIcon = _ => new IconSave();
            // the form dialog keeps only the classes that begin with "wx"
            Classes = ["wx-kleenestar-field-edit-wizard"];
            ItemId = context => context.Request.GetParameter<FieldIdParameter>()?.Value?.ToString();
        }
    }
}
