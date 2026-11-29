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
    /// Provides the shared wizard for creating and editing field definitions and configuration.
    /// </summary>
    public abstract class FieldWizardFragmentBase : FragmentControlDataWizard
    {
        /// <summary>
        /// Gets the hidden input carrying the class the field is created in.
        /// </summary>
        /// <remarks>
        /// The form posts to the field collection, whose route names no class, so the class
        /// of the page the form was opened from has to travel in the payload — a field
        /// cannot be inserted without it.
        /// </remarks>
        public PresetHiddenInput ClassId { get; } = new()
        {
            Name = _ => nameof(Model.Entities.Field.ClassId),
            Value = context => context.Request.GetParameter<ClassIdParameter>()?.Value
        };

        /// <summary>
        /// Gets the input text control for specifying the name of the field.
        /// </summary>
        public ControlDataFormItemInputUnique FieldName { get; } = new()
        {
            Name = _ => nameof(Model.Entities.Field.Name),
            Label = _ => "kleenestar.core:field.name.label",
            Placeholder = _ => "kleenestar.core:field.name.placeholder",
            Help = _ => "kleenestar.core:field.name.help",
            Required = _ => true,
            ServiceFactory = context => DataServiceDescriptor.QueryData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Fields.UniqueName>()
                .Add(new WebExpress.WebCore.WebUri.UriQuery("exclude", context.Request.GetParameter<FieldIdParameter>()?.Value?.ToString() ?? "")).ToString())};

        /// <summary>
        /// Gets the input text control for specifying the description of the field.
        /// </summary>
        public ControlFormItemInputText Description { get; } = new ControlFormItemInputText()
        {
            Name = _ => nameof(Model.Entities.Field.Description),
            Label = _ => "kleenestar.core:field.description.label",
            Placeholder = _ => "kleenestar.core:field.description.placeholder",
            Format = _ => TypeEditTextFormat.Wysiwyg,
            LinkLibraryUri = CoreHub.EditorLinkLibrary,
            Required = _ => false
        };

        /// <summary>
        /// Gets the input text control for specifying the help text of the field.
        /// </summary>
        public ControlFormItemInputText HelpText { get; } = new()
        {
            Name = _ => nameof(Model.Entities.Field.HelpText),
            Label = _ => "kleenestar.core:field.helptext.label",
            Placeholder = _ => "kleenestar.core:field.helptext.placeholder",
            Required = _ => false
        };

        /// <summary>
        /// Gets the input text control for specifying the placeholder of the field.
        /// </summary>
        public ControlFormItemInputText FieldPlaceholder { get; } = new()
        {
            Name = _ => nameof(Model.Entities.Field.Placeholder),
            Label = _ => "kleenestar.core:field.placeholder.label",
            Placeholder = _ => "kleenestar.core:field.placeholder.placeholder",
            Required = _ => false
        };

        /// <summary>
        /// Gets the input selection control for the field type.
        /// </summary>
        public ControlDataFormItemInputSelection FieldTypeSelection { get; } = new()
        {
            Name = _ => nameof(Model.Entities.Field.FieldType),
            Label = _ => "kleenestar.core:field.fieldtype.label",
            Placeholder = _ => "kleenestar.core:field.fieldtype.placeholder",
            Help = _ => "kleenestar.core:field.fieldtype.help",
            StickySelection = _ => true,
            ServiceFactory = _ => DataServiceDescriptor.QueryData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Fields.FieldType>().ToString())};

        /// <summary>
        /// Gets the input selection control for the cardinality.
        /// </summary>
        public ControlDataFormItemInputSelection CardinalitySelection { get; } = new()
        {
            Name = _ => nameof(Model.Entities.Field.Cardinality),
            Label = _ => "kleenestar.core:field.cardinality.label",
            Placeholder = _ => "kleenestar.core:field.cardinality.placeholder",
            Help = _ => "kleenestar.core:field.cardinality.help",
            StickySelection = _ => true,
            ServiceFactory = _ => DataServiceDescriptor.QueryData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Fields.Cardinality>().ToString())};

        /// <summary>
        /// Gets the checkbox control for the required flag.
        /// </summary>
        public ControlFormItemInputCheck FieldRequired { get; } = new()
        {
            Name = _ => nameof(Model.Entities.Field.Required),
            Label = _ => "kleenestar.core:field.required.label",
            Help = _ => "kleenestar.core:field.required.help",
            Layout = _ => TypeLayoutCheck.Switch
        };

        /// <summary>
        /// Gets the checkbox control for the unique flag.
        /// </summary>
        public ControlFormItemInputCheck FieldUnique { get; } = new()
        {
            Name = _ => nameof(Model.Entities.Field.Unique),
            Label = _ => "kleenestar.core:field.unique.label",
            Help = _ => "kleenestar.core:field.unique.help",
            Layout = _ => TypeLayoutCheck.Switch
        };

        /// <summary>
        /// Gets the checkbox control for the deprecated flag.
        /// </summary>
        public ControlFormItemInputCheck FieldDeprecated { get; } = new()
        {
            Name = _ => nameof(Model.Entities.Field.Deprecated),
            Label = _ => "kleenestar.core:field.deprecated.label",
            Help = _ => "kleenestar.core:field.deprecated.help",
            Layout = _ => TypeLayoutCheck.Switch
        };

        /// <summary>
        /// Gets the input selection control for the access modifier.
        /// </summary>
        public ControlDataFormItemInputSelection AccessModifierSelection { get; } = new()
        {
            Name = _ => nameof(Model.Entities.Field.AccessModifier),
            Label = _ => "kleenestar.core:field.accessmodifier.label",
            Placeholder = _ => "kleenestar.core:field.accessmodifier.placeholder",
            Help = _ => "kleenestar.core:field.accessmodifier.help",
            StickySelection = _ => true,
            ServiceFactory = _ => DataServiceDescriptor.QueryData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Fields.AccessModifier>().ToString())};

        /// <summary>
        /// Gets the input text control for specifying the default specification.
        /// </summary>
        public ControlFormItemInputText DefaultSpec { get; } = new()
        {
            Name = _ => nameof(Model.Entities.Field.DefaultSpec),
            Label = _ => "kleenestar.core:field.defaultspec.label",
            Placeholder = _ => "kleenestar.core:field.defaultspec.placeholder",
            Help = _ => "kleenestar.core:field.defaultspec.help",
            Required = _ => false
        };

        /// <summary>
        /// Gets the input selection control for the state.
        /// </summary>
        public StateInputSelection FieldState { get; } = new()
        {
            Name = _ => nameof(Model.Entities.Field.State),
            DefaultValue = _ => global::KleeneStar.Model.Entities.FieldStateExtensions.Id(global::KleeneStar.Model.Entities.FieldState.Active).ToString(),
            Label = _ => "kleenestar.core:field.state.label",
            Placeholder = _ => "kleenestar.core:field.state.placeholder",
            Help = _ => "kleenestar.core:field.state.help",
            ServiceFactory = _ => DataServiceDescriptor.QueryData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Fields.State>().ToString())};

        /// <summary>
        /// Initializes the shared field wizard.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        protected FieldWizardFragmentBase(IFragmentContext fragmentContext) : base(fragmentContext)
        {
            this.DataService<global::KleeneStar.Core.WWW.Api._1_.Fields.Index>();
            FieldTypeSelection.Required = _ => true;
        }

        /// <summary>
        /// Renders the field wizard with a dynamically loaded configuration step.
        /// </summary>
        /// <param name="renderContext">The rendering context.</param>
        /// <param name="visualTree">The visual tree.</param>
        /// <returns>The rendered wizard.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            if (!FragmentContext.Check(renderContext?.Request))
            {
                return null;
            }

            var general = new ControlDataWizardPage("general")
            {
                Title = _ => "kleenestar.core:field.wizard.general",
                SummarySource = _ => nameof(Model.Entities.Field.Name)
            };
            general.Add(ClassId, FieldName, FieldTypeSelection);
            var presentation = new ControlDataWizardPage("presentation")
            {
                Title = _ => "kleenestar.core:field.wizard.presentation"
            };
            presentation.Add(Description, HelpText, FieldPlaceholder);
            var rules = new ControlDataWizardPage("rules")
            {
                Title = _ => "kleenestar.core:field.wizard.rules"
            };
            rules.Add(CardinalitySelection, FieldRequired, FieldUnique, FieldDeprecated,
                AccessModifierSelection, DefaultSpec, FieldState);
            var configuration = new ControlDataWizardPage("configuration")
            {
                Title = _ => "kleenestar.core:field.wizard.configuration",
                Uri = context => CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Fields.Form>()
                    .Add(new WebExpress.WebCore.WebUri.UriQuery("id", ItemId?.Invoke(context) ?? ""))
            };

            return Render(renderContext, visualTree, [general, presentation, rules, configuration]);
        }
    }
}
