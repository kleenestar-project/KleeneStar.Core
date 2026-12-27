using KleeneStar.Core.WebApproval;
using KleeneStar.Core.WebAttribute;
using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebDataImport;
using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Core.WebScope;
using KleeneStar.Model.Entities;
using WebExpress.WebApp.WebMessageQueue;
using System.Linq;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebApp.WebPage;
using WebExpress.WebApp.WebScope;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebPage;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Imports._workspacekey_.Definitions._importid_
{
    /// <summary>
    /// An import: where it reads from, how its columns are mapped, when it runs and what its
    /// latest runs did.
    /// </summary>
    [WebIcon<IconDownload>]
    [Title("kleenestar.core:import.title")]
    [SegmentGuid<ImportIdParameter>]
    [Scope<IScopeGeneral>]
    [Scope<IScopeWorkspaceAdministration>]
    public sealed class Index : IPage<VisualTreeWebApp>, IScopeGeneral, IScopeWorkspaceAdministration
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Index()
        {
        }

        /// <summary>
        /// Processing of the resource.
        /// </summary>
        /// <param name="renderContext">The context for rendering the page.</param>
        /// <param name="visualTree">The visual tree of the web application.</param>
        public void Process(IRenderContext renderContext, VisualTreeWebApp visualTree)
        {
            Show(renderContext, visualTree, false);
        }

        /// <summary>
        /// Builds the page, or the preview of the list.
        /// </summary>
        internal static void Show(IRenderContext renderContext, VisualTreeWebApp visualTree, bool preview)
        {
            var request = renderContext.Request;
            var workspace = ImportPages.Open(renderContext, visualTree, request.Uri);
            var keyParameter = request.GetParameter<WorkspaceKeyParameter>();
            var definition = ImportPages.Definition(renderContext, workspace);
            var headline = visualTree.Content.MainPanel.Headline;

            string Translate(string key) => I18N.Translate(request, key);

            headline.Title = "kleenestar.core:import.title";

            if (!preview)
            {
                var overview = ImportPages.Overview(keyParameter);

                headline.AddPrologue(new ControlButtonLink("import-back")
                {
                    Text = _ => "kleenestar.core:import.back",
                    Icon = _ => new IconArrowLeft(),
                    Margin = _ => new PropertySpacingMargin(PropertySpacing.Space.Two),
                    BackgroundColor = _ => new PropertyColorButton(TypeColorButton.Secondary),
                    Outline = _ => true,
                    Uri = _ => overview
                });
            }

            if (definition is null)
            {
                return;
            }

            var name = definition.Name;

            headline.Title = name;
            Actions(visualTree, keyParameter, definition, preview);

            var source = CoreHub.ImportSourceManager.Get(definition.SourceType);
            var properties = new ControlDescriptionList("import-properties") { Horizontal = _ => true };

            void Property(string key, IHtmlNode value)
            {
                properties.Add(new ControlDescriptionListItem(null, new ControlNode(value)) { Term = _ => Translate(key) });
            }

            void Text(string key, string value)
            {
                Property(key, HtmlNodes.Span(null, HtmlNodes.Text(value)));
            }

            Property("kleenestar.core:import.state", ApprovalSheet.Line
            (
                ApprovalSheet.Icon(ChoiceIcon.State(definition.Enabled ? "active" : "disabled")),
                HtmlNodes.Text(Translate(definition.Enabled ? "kleenestar.core:import.state.active" : "kleenestar.core:import.state.disabled"))
            ));
            Property("kleenestar.core:import.class", ApprovalSheet.Class(definition.ClassId));
            Text("kleenestar.core:import.sourcetype", Translate(source?.Name ?? definition.SourceType));

            var settings = ImportManager.ReadMap(definition.Settings);

            foreach (var setting in source?.Settings(workspace) ?? [])
            {
                if (settings.TryGetValue(setting.Key, out var value))
                {
                    Text(setting.Label, value);
                }
            }

            Text("kleenestar.core:import.schedule", ImportPages.Schedule(definition, Translate, request.Culture));

            if (definition.NextRun is not null)
            {
                Property("kleenestar.core:import.next", ApprovalSheet.Moment(definition.NextRun.Value, request));
            }

            visualTree.Content.MainPanel.AddPrimary(properties);

            if (!preview && definition.SourceType == ImportUpload.SourceType)
            {
                visualTree.Content.MainPanel.AddPrimary(ImportUpload.Zone(workspace, definition));
            }
            visualTree.Content.MainPanel.AddPrimary(ApprovalSheet.Heading("kleenestar.core:import.wizard.mapping.title"));
            // an import saved before its columns were assigned has nothing to list
            visualTree.Content.MainPanel.AddPrimary(string.IsNullOrWhiteSpace(definition.KeyColumn)
                ? ImportPages.Note("kleenestar.core:import.mapping.none")
                : Mapping(definition, Translate));
            visualTree.Content.MainPanel.AddPrimary(ApprovalSheet.Heading("kleenestar.core:import.runs"));
            visualTree.Content.MainPanel.AddPrimary(Runs(keyParameter, definition));
        }

        private static void Actions(VisualTreeWebApp visualTree, WorkspaceKeyParameter keyParameter, ImportDefinition definition, bool preview)
        {
            var headline = visualTree.Content.MainPanel.Headline;
            var run = ImportPages.Uri<Run>(keyParameter, definition.Id);
            var edit = ImportPages.Uri<Edit>(keyParameter, definition.Id);
            var delete = ImportPages.Uri<Delete>(keyParameter, definition.Id);

            if (preview)
            {
                var full = ImportPages.Uri<Index>(keyParameter, definition.Id);

                headline.AddSecondary(new ControlButtonLink("import-preview-open")
                {
                    Text = _ => "kleenestar.core:object.preview.open.label",
                    Tooltip = _ => "kleenestar.core:object.preview.open.label",
                    Icon = _ => new IconArrowUpRightFromSquare(),
                    Uri = _ => full,
                    Outline = _ => true,
                    Size = _ => TypeSizeButton.Small,
                    Margin = _ => new PropertySpacingMargin(PropertySpacing.Space.Two, PropertySpacing.Space.None, PropertySpacing.Space.None, PropertySpacing.Space.None)
                });
            }
            else
            {
                headline.AddPrimary(new ControlButtonLink("import-run")
                {
                    Text = _ => "kleenestar.core:import.run.now",
                    Icon = _ => new IconPlay(),
                    PrimaryAction = _ => new ActionModal("modal-form", run, TypeModalSize.Default),
                    BackgroundColor = _ => new PropertyColorButton(TypeColorButton.Primary)
                });
            }

            headline.More.AddPrimary(new ControlDropdownItemLink("import-edit")
            {
                Text = _ => "webexpress.webapp:edit.label",
                Icon = _ => new IconPen(),
                PrimaryAction = _ => new ActionModal("modal-form", edit, TypeModalSize.ExtraLarge)
            });
            headline.More.AddSecondary(new ControlDropdownItemLink("import-delete")
            {
                Text = _ => "webexpress.webapp:delete.label",
                Icon = _ => new IconTrash(),
                Color = _ => TypeColorText.Danger,
                PrimaryAction = _ => new ActionModal("modal-form", delete, TypeModalSize.Small)
            });
        }

        private static IControlTable Mapping(ImportDefinition definition, System.Func<string, string> translate)
        {
            var table = new ControlTable() { Striped = _ => TypeStripedTable.Row }.AddColumns
            (
                TableTemplates.PageColumn(translate("kleenestar.core:import.attribute")),
                TableTemplates.PageColumn(translate("kleenestar.core:import.mapping.source")),
                TableTemplates.PageColumn(translate("kleenestar.core:import.mapping.condition"))
            );
            var fields = ClassFields.Active(definition.ClassId);
            var targets = ImportBlocks.Targets(fields);

            string Attribute(string target) => targets.FirstOrDefault(x => string.Equals(x.Target, target, System.StringComparison.OrdinalIgnoreCase)) is { Target: not null } known
                ? translate(known.Label)
                : target;

            var rows = ImportBlocks.Describe(definition.Mapping, Attribute, translate)
                .Prepend((Attribute: translate("kleenestar.core:import.key"), Source: definition.KeyColumn, Condition: string.Empty));

            foreach (var (attribute, source, condition) in rows)
            {
                table.AddRow(new ControlTableCell() { Text = _ => attribute }, new ControlTableCell() { Text = _ => source }, new ControlTableCell() { Text = _ => condition });
            }

            return table;
        }

        // a table of its own endpoint: it reads again when a run starts or ends
        private static IControl Runs(WorkspaceKeyParameter keyParameter, ImportDefinition definition)
        {
            var uri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Imports._workspacekey_.Runs>()?.BindParameters(keyParameter)?.ToString();
            var id = definition.Id;

            return new ControlDataTable("import-runs")
            {
                ServiceFactory = _ => DataServiceDescriptor
                    .TableData($"{uri}?id={id}")
                    .WithDomain(DataChangedNotifier.DomainName(typeof(ImportRun))),
                PageSize = _ => 50,
                EmptyText = _ => "kleenestar.core:import.runs.none"
            };
        }
    }
}
