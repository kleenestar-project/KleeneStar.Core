using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebWorkspaceTemplate;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebApiControl;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebApp.WebFragment;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment.Workspace
{
    /// <summary>
    /// The wizard that creates a workspace: first what kind of workspace it is to be, then what
    /// it is called, then how it relates to other workspaces and which tenants it belongs to.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The template comes first because it is the decision and the rest is paperwork. A
    /// workspace is not a name and a key - it is a set of classes, and choosing them
    /// one at a time afterwards is the afternoon the templates exist to save. Asking for the
    /// shape first also lets the chosen template propose the key, which is the one field nobody
    /// has an opinion about until they have had to invent one.
    /// </para>
    /// <para>
    /// The templates come from <see cref="WebManager.IWorkspaceTemplateManager"/>, which reads
    /// them out of the installed plugins. The step therefore has nothing of its own to offer when
    /// no plugin ships any - which is why it always carries the empty-workspace card as well:
    /// a workspace set up by hand has to stay one click away, and on a bare installation it is
    /// the only way through.
    /// </para>
    /// <para>
    /// This mirrors the object wizard (<see cref="Object.ObjectAddFormFragment"/>), which asks
    /// for the workspace, the class and the template before it asks for values, for the same
    /// reason.
    /// </para>
    /// <para>
    /// The details and settings steps are the steps of <see cref="WorkspaceWizardFragmentBase"/>,
    /// with the blueprint selection added to the settings.
    /// </para>
    /// <para>
    /// The fragment is not cached: its cards are added while it renders, which one instance
    /// serving several requests at once does not survive.
    /// </para>
    /// </remarks>
    [Section<SectionContentPreferences>]
    [Scope<global::KleeneStar.Core.WWW.Workspaces.Add>]
    public sealed class WorkspaceAddFormFragment : FragmentControlDataWizard
    {
        private const string StepTemplate = "step-template";
        private const string StepGeneral = "step-general";
        private const string StepSettings = "step-settings";

        /// <summary>
        /// The value the "empty workspace" card carries. It is not a template key, so the create
        /// endpoint reads it as "no template was chosen" and creates no classes.
        /// </summary>
        internal const string NoTemplate = "none";

        /// <summary>
        /// The name of the field the chosen template travels to the create endpoint in.
        /// </summary>
        internal const string TemplateField = "TemplateKey";

        /// <summary>
        /// The name of the field the chosen blueprint workspace travels to the create endpoint in.
        /// </summary>
        internal const string BlueprintField = "BlueprintWorkspaceId";

        /// <summary>
        /// Gets the selection of the blueprint workspace whose shared data structures the new
        /// workspace follows.
        /// </summary>
        /// <remarks>
        /// A template sets a workspace up once; a blueprint workspace keeps providing its blueprint
        /// classes afterwards. Both can be combined: the template gives the workspace its pages and
        /// views, the blueprint the structures several workspaces share.
        /// </remarks>
        public ControlDataFormItemInputSelection BlueprintSelection { get; } = new()
        {
            Name = _ => BlueprintField,
            Label = _ => "kleenestar.core:workspace.blueprint.label",
            Placeholder = _ => "kleenestar.core:workspace.blueprint.placeholder",
            Help = _ => "kleenestar.core:workspace.blueprint.help",
            ServiceFactory = _ => DataServiceDescriptor.QueryData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Workspaces.Blueprints>().ToString())
        };

        /// <summary>
        /// Gets the tile control for choosing the shape of the workspace.
        /// </summary>
        public ControlFormItemInputTile TemplateSelection { get; } = new()
        {
            Name = _ => TemplateField,
            Help = _ => "kleenestar.core:workspace.add.template.help",
            Searchable = _ => true,
            SearchPlaceholder = _ => "kleenestar.core:workspace.add.template.search",
            EmptyText = _ => "kleenestar.core:workspace.add.template.empty",
            Columns = _ => 2,
            Required = _ => true
        };

        /// <summary>
        /// Gets the input text control for specifying the key of the workspace.
        /// </summary>
        public ControlDataFormItemInputUnique Key { get; } = new()
        {
            Name = _ => nameof(Model.Entities.Workspace.Key),
            Label = _ => "kleenestar.core:workspace.key.label",
            Placeholder = _ => "kleenestar.core:workspace.key.placeholder",
            Help = _ => "kleenestar.core:workspace.key.help",
            Required = _ => true,
            MaxLength = _ => 10,
            ServiceFactory = _ => DataServiceDescriptor.QueryData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Workspaces.UniqueKey>().ToString())
        };

        /// <summary>
        /// Gets the input text control for specifying the name of the workspace.
        /// </summary>
        public ControlDataFormItemInputUnique WorkspaceName { get; } = new()
        {
            Name = _ => nameof(Model.Entities.Workspace.Name),
            Label = _ => "kleenestar.core:workspace.name.label",
            Placeholder = _ => "kleenestar.core:workspace.name.placeholder",
            Help = _ => "kleenestar.core:workspace.name.help",
            Required = _ => true,
            ServiceFactory = _ => DataServiceDescriptor.QueryData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Workspaces.UniqueName>().ToString())
        };

        /// <summary>
        /// Gets the input tag definition for the category field.
        /// </summary>
        public ControlFormItemInputTag Category { get; } = new()
        {
            Name = _ => nameof(Model.Entities.Workspace.Categories),
            Label = _ => "kleenestar.core:workspace.category.label",
            Placeholder = _ => "kleenestar.core:workspace.category.placeholder",
            Help = _ => "kleenestar.core:workspace.category.help"
        };

        /// <summary>
        /// Gets the input text control for specifying the description of the workspace.
        /// </summary>
        public ControlFormItemInputText Description { get; } = new()
        {
            Name = _ => nameof(Model.Entities.Workspace.Description),
            Label = _ => "kleenestar.core:workspace.description.label",
            Placeholder = _ => "kleenestar.core:workspace.description.placeholder",
            Format = _ => TypeEditTextFormat.Wysiwyg,
            LinkLibraryUri = CoreHub.EditorLinkLibrary,
            Required = _ => false
        };

        /// <summary>
        /// Gets the input selection control for the inherited workspace.
        /// </summary>
        public ControlDataFormItemInputSelection InheritedSelection { get; } = new()
        {
            Name = _ => "InheritedId",
            Label = _ => "kleenestar.core:workspace.inherited.label",
            Placeholder = _ => "kleenestar.core:workspace.inherited.placeholder",
            Help = _ => "kleenestar.core:workspace.inherited.help",
            ServiceFactory = _ => DataServiceDescriptor.QueryData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Workspaces.Inherited>().ToString())
        };

        /// <summary>
        /// Gets the input selection control for the access modifier.
        /// </summary>
        public ControlDataFormItemInputSelection AccessModifierSelection { get; } = new()
        {
            Name = _ => "AccessModifier",
            Label = _ => "kleenestar.core:workspace.accessmodifier.label",
            Placeholder = _ => "kleenestar.core:workspace.accessmodifier.placeholder",
            Help = _ => "kleenestar.core:workspace.accessmodifier.help",
            StickySelection = _ => true,
            ServiceFactory = _ => DataServiceDescriptor.QueryData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Workspaces.AccessModifier>().ToString())
        };

        /// <summary>
        /// Gets the checkbox control for the sealed flag.
        /// </summary>
        public ControlFormItemInputCheck WorkspaceSealed { get; } = new()
        {
            Name = _ => "Sealed",
            Label = _ => "kleenestar.core:workspace.sealed.label",
            Help = _ => "kleenestar.core:workspace.sealed.help",
            Layout = _ => TypeLayoutCheck.Switch
        };

        /// <summary>
        /// Gets the checkbox control for the abstract flag: the workspace is a base for workspaces
        /// of the same kind and holds no objects of its own.
        /// </summary>
        public ControlFormItemInputCheck WorkspaceAbstract { get; } = new()
        {
            Name = _ => nameof(Model.Entities.Workspace.Abstract),
            Label = _ => "kleenestar.core:workspace.abstract.label",
            Help = _ => "kleenestar.core:workspace.abstract.help",
            Layout = _ => TypeLayoutCheck.Switch
        };

        /// <summary>
        /// Gets the multi-select naming the tenants the workspace is assigned to.
        /// </summary>
        public ControlDataFormItemInputSelection Tenant { get; } = new()
        {
            Name = _ => nameof(Model.Entities.Workspace.TenantIds),
            Label = _ => "kleenestar.core:workspace.tenant.label",
            Placeholder = _ => "kleenestar.core:workspace.tenant.placeholder",
            Help = _ => "kleenestar.core:workspace.tenant.help",
            MultiSelect = _ => true,
            ServiceFactory = _ => DataServiceDescriptor.QueryData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Workspaces.Tenants>().ToString())
        };

        /// <summary>
        /// Gets the input selection control for the state.
        /// </summary>
        public StateInputSelection WorkspaceState { get; } = new()
        {
            Name = _ => nameof(Model.Entities.Workspace.State),
            DefaultValue = _ => global::KleeneStar.Model.Entities.WorkspaceStateExtensions.Id(global::KleeneStar.Model.Entities.WorkspaceState.Active).ToString(),
            Label = _ => "kleenestar.core:workspace.state.label",
            Placeholder = _ => "kleenestar.core:workspace.state.placeholder",
            Help = _ => "kleenestar.core:workspace.state.help",
            ServiceFactory = _ => DataServiceDescriptor.QueryData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Workspaces.State>().ToString())
        };

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public WorkspaceAddFormFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            var step1 = new ControlDataWizardPage(StepTemplate)
            {
                Title = _ => "kleenestar.core:workspace.add.step.template.title",
                Subtitle = _ => "kleenestar.core:workspace.add.step.template.subtitle",
                SummarySource = _ => TemplateField
            };
            step1.Add(TemplateSelection);

            var step2 = new ControlDataWizardPage(StepGeneral)
            {
                Title = _ => "kleenestar.core:workspace.wizard.step.general.title",
                Subtitle = _ => "kleenestar.core:workspace.wizard.step.general.subtitle"
            };
            step2.Add(Key);
            step2.Add(WorkspaceName);
            step2.Add(Category);
            step2.Add(Description);

            var step3 = new ControlDataWizardPage(StepSettings)
            {
                Title = _ => "kleenestar.core:workspace.wizard.step.settings.title",
                Subtitle = _ => "kleenestar.core:workspace.add.step.settings.subtitle"
            };
            step3.Add(InheritedSelection);
            step3.Add(BlueprintSelection);
            step3.Add(AccessModifierSelection);
            step3.Add(WorkspaceAbstract);
            step3.Add(WorkspaceSealed);
            step3.Add(Tenant);
            step3.Add(WorkspaceState);

            Add(step1, step2, step3);

            Mode = _ => TypeRestFormMode.Add;
            FinishLabel = _ => "kleenestar.core:workspace.add.submit.label";
            FinishIcon = _ => new IconPlus();

            // the wizard shapes its own load and submit requests and picks the method per
            // request, so it takes the endpoint and nothing else - a pinned method would leave
            // the last step submitting a read
            this.DataService<global::KleeneStar.Core.WWW.Api._1_.Workspaces.Index>();
        }

        /// <summary>
        /// Renders the wizard with the template cards from what the installed plugins
        /// currently offer.
        /// </summary>
        /// <remarks>
        /// The cards are built per request rather than once in the constructor, because a plugin
        /// may be installed or removed while the host runs and the catalogue has to follow it.
        /// </remarks>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <returns>An HTML node representing the rendered control.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            PopulateTemplateSelection(renderContext);

            return base.Render(renderContext, visualTree);
        }

        /// <summary>
        /// Adds the template cards.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        private void PopulateTemplateSelection(IRenderControlContext renderContext)
        {
            foreach (var context in CoreHub.WorkspaceTemplateManager.WorkspaceTemplates)
            {
                TemplateSelection.Add(BuildCard(renderContext, context.Template));
            }

            TemplateSelection.Add(BuildEmptyCard());
        }

        /// <summary>
        /// Builds the card of one template.
        /// </summary>
        /// <remarks>
        /// The card states the classes the template creates rather than only naming the template,
        /// because that is what is actually being chosen; and it projects the suggested key into
        /// the key field of the next step, which is the one field nobody has an opinion about
        /// until they have had to invent one.
        /// </remarks>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="template">The template the card stands for.</param>
        /// <returns>The card.</returns>
        private static IControlTileCard BuildCard(IRenderControlContext renderContext, IWorkspaceTemplate template)
        {
            var classes = (template.Classes ?? []).ToList();
            var names = string.Join(", ", classes.Select(x => I18N.Translate(renderContext, x.Name)));

            var card = new ControlTileCard(template.Key)
            {
                Header = _ => template.Name,
                Icon = _ => template.Icon,
                Badge = _ => template.SuggestedKey,
                BadgeColor = _ => new PropertyColorTile(TypeColorTile.Primary),
                Bindings = _ => new Dictionary<string, string>
                {
                    [nameof(Model.Entities.Workspace.Key)] = template.SuggestedKey
                }
            };

            card.Add(new ControlText { Text = _ => template.Description });

            if (classes.Count > 0)
            {
                card.AddFooter(new ControlText
                {
                    Text = _ => I18N.Translate(renderContext, "kleenestar.core:workspace.add.template.classes", classes.Count),
                    TextColor = _ => new PropertyColorText(TypeColorText.Secondary),
                    Format = _ => TypeFormatText.Small
                });

                card.AddFooter(new ControlText
                {
                    Text = _ => names,
                    TextColor = _ => new PropertyColorText(TypeColorText.Muted),
                    Format = _ => TypeFormatText.Small
                });
            }

            return card;
        }

        /// <summary>
        /// Builds the card that stands for creating a workspace without a template.
        /// </summary>
        /// <returns>The card.</returns>
        private static IControlTileCard BuildEmptyCard()
        {
            var card = new ControlTileCard(NoTemplate)
            {
                Header = _ => "kleenestar.core:workspace.add.template.none.label",
                Icon = _ => new IconFile(),

                // it is offered whatever the search says: a workspace set up by hand must stay
                // reachable, and typing a word no card matches must not leave the step with no
                // way on
                AlwaysVisible = _ => true
            };

            card.Add(new ControlText { Text = _ => "kleenestar.core:workspace.add.template.none.description" });

            return card;
        }
    }
}
