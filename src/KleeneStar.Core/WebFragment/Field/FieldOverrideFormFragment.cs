using KleeneStar.Core.WebParameter;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebApp.WebFragment;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebUri;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WebFragment.Field
{
    /// <summary>
    /// Provides the wizard for inherited field settings in the selected class.
    /// </summary>
    [Section<SectionContentPreferences>]
    [Scope<global::KleeneStar.Core.WWW.Fields._classid_.Override>]
    [Cache]
    public sealed class FieldOverrideFormFragment : FragmentControlDataWizard
    {
        /// <summary>
        /// Initializes the inheritance switches and editable presentation values.
        /// </summary>
        /// <param name="fragmentContext">The fragment context.</param>
        public FieldOverrideFormFragment(IFragmentContext fragmentContext) : base(fragmentContext)
        {
            Mode = _ => TypeRestFormMode.Edit;
            FinishLabel = _ => "kleenestar.core:field.wizard.finish.edit";
            FinishIcon = _ => new IconSave();
            ItemId = context => context.Request.GetParameter("fieldid")?.Value;
            ServiceFactory = context => DataServiceDescriptor.FormData(
                CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Fields.Overrides>()
                    .Add(new UriQuery("target", context.Request.GetParameter<ClassIdParameter>()?.Value)).ToString());

            var labelSwitch = Switch("OverrideLabel", "kleenestar.core:field.override.label");
            var helpSwitch = Switch("OverrideHelp", "kleenestar.core:field.override.help");
            var requiredSwitch = Switch("OverrideRequired", "kleenestar.core:field.override.required");
            var label = new ControlFormItemInputText
            {
                Name = _ => "Label", Label = _ => "kleenestar.core:field.name.label"
            };
            var help = new ControlFormItemInputText
            {
                Name = _ => "HelpText", Label = _ => "kleenestar.core:field.helptext.label"
            };
            var required = Switch("Required", "kleenestar.core:field.required.label");
            var presentation = new ControlDataWizardPage("presentation")
            {
                Title = _ => "kleenestar.core:field.wizard.presentation"
            };
            presentation.Add(new ControlFormItemStaticText { Text = _ => "kleenestar.core:field.override.hint" },
                labelSwitch, label, helpSwitch, help);
            var rules = new ControlDataWizardPage("rules")
            {
                Title = _ => "kleenestar.core:field.wizard.rules"
            };
            rules.Add(requiredSwitch, required);
            Add(presentation, rules);
        }

        /// <summary>
        /// Creates a boolean switch with a stable payload name.
        /// </summary>
        /// <param name="name">The payload property.</param>
        /// <param name="label">The translated label key.</param>
        /// <returns>The switch.</returns>
        private static ControlFormItemInputCheck Switch(string name, string label)
        {
            return new ControlFormItemInputCheck
            {
                Name = _ => name, Label = _ => label, Layout = _ => TypeLayoutCheck.Switch
            };
        }
    }
}
