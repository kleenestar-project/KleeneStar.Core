using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebParameter;
using KleeneStar.Model.Entities;
using System;
using System.Linq;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebPage;
using WebExpress.WebCore.WebUri;
using WebExpress.WebIndex.Queries;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WebDataImport
{
    /// <summary>
    /// The wizard an import is set up and changed with: source, connection, mapping and
    /// schedule. The steps after the first are rendered by the server
    /// (<c>/api/1/imports/{key}/form</c>), because they follow from the answers before them.
    /// </summary>
    internal static class ImportWizard
    {
        private const string Prefix = "kleenestar.core:import.wizard";

        public static ControlDataWizard Build(Workspace workspace, ImportDefinition definition, IRenderContext renderContext)
        {
            var key = new WorkspaceKeyParameter(workspace.Key);
            var api = CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Imports._workspacekey_.Index>()?.BindParameters(key)?.ToString();
            IUri Part(string part) => CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Imports._workspacekey_.Form>()?
                .BindParameters(key)?
                .Add(new UriQuery("part", part));

            var wizard = new ControlDataWizard("import-wizard")
            {
                ServiceFactory = _ => DataServiceDescriptor.FormData(api),
                ItemId = _ => definition?.Id.ToString(),
                Mode = _ => definition is null ? TypeRestFormMode.Add : TypeRestFormMode.Edit,
                Method = _ => RequestMethod.POST,
                FinishLabel = _ => definition is null ? $"{Prefix}.finish.add" : $"{Prefix}.finish.edit",
                FinishIcon = _ => definition is null ? new IconPlus() : new IconSave(),
                SuccessAction = _ => TypeRestFormSuccess.FollowUri
            };

            ControlDataWizardPage Loaded(string part) => new(part)
            {
                Title = _ => $"{Prefix}.{part}.title",
                Subtitle = _ => $"{Prefix}.{part}.subtitle",
                Uri = _ => Part(part)
            };

            wizard.Add
            (
                SourcePage(workspace, definition, renderContext),
                Loaded("source"),
                Loaded("mapping"),
                Loaded("schedule"),
                Loaded("time")
            );

            return wizard;
        }

        private static ControlDataWizardPage SourcePage(Workspace workspace, ImportDefinition definition, IRenderContext renderContext)
        {
            string Translate(string text) => I18N.Translate(renderContext, text);

            var page = new ControlDataWizardPage("origin")
            {
                Title = _ => $"{Prefix}.origin.title",
                Subtitle = _ => $"{Prefix}.origin.subtitle",
                SummarySource = _ => "name"
            };

            page.Add(new PresetHiddenInput("import-id") { Name = _ => "id", Value = _ => definition?.Id.ToString() ?? string.Empty });
            page.Add(new ControlFormItemInputText("import-name")
            {
                Name = _ => "name",
                Label = _ => "kleenestar.core:import.name",
                Placeholder = _ => $"{Prefix}.origin.name.placeholder",
                MaxLength = _ => 128,
                Required = _ => true
            });

            // the class and the source of an import are fixed: the objects it knows belong to them
            if (definition is not null)
            {
                var className = CoreHub.ClassManager.GetClass(definition.ClassId)?.Name;
                var sourceName = Translate(CoreHub.ImportSourceManager.Get(definition.SourceType)?.Name ?? definition.SourceType);

                page.Add
                (
                    new ControlFormItemStaticText() { Label = _ => "kleenestar.core:import.class", Text = _ => className },
                    new ControlFormItemStaticText() { Label = _ => "kleenestar.core:import.sourcetype", Text = _ => sourceName }
                );

                return page;
            }

            var classes = new ControlFormItemInputSelection("import-class")
            {
                Name = _ => "classId",
                Label = _ => "kleenestar.core:import.class",
                Placeholder = _ => $"{Prefix}.origin.class.placeholder",
                Help = _ => $"{Prefix}.origin.class.help",
                Required = _ => true,
                StickySelection = _ => true
            };

            foreach (var item in CoreHub.ClassManager
                .GetClasses(new Query<Class>().WhereEquals(x => x.WorkspaceId, workspace.Id))
                .Where(x => x.State == ClassState.Active)
                .OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase))
            {
                var name = item.Name;
                var image = item.Icon?.Uri;

                classes.Add(new ControlFormItemInputSelectionItem(item.Id.ToString())
                {
                    Text = _ => name,
                    Image = _ => image,
                    Icon = _ => image is null ? new IconClass() : null
                });
            }

            var sources = new ControlFormItemInputSelection("import-source")
            {
                Name = _ => "sourceType",
                Label = _ => "kleenestar.core:import.sourcetype",
                Help = _ => $"{Prefix}.origin.source.help",
                Required = _ => true,
                StickySelection = _ => true
            };

            foreach (var source in CoreHub.ImportSourceManager.Sources)
            {
                var text = $"{Translate(source.Name)} - {Translate(source.Description)}";
                var icon = source.Icon;

                sources.Add(new ControlFormItemInputSelectionItem(source.Key) { Text = _ => text, Icon = _ => icon });
            }

            page.Add(classes, sources);

            return page;
        }
    }
}
