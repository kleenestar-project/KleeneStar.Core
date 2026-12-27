using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebDataImport;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex;
using WebExpress.WebIndex.Queries;
using WebExpress.WebIndex.Wql;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Api._1_.Imports._workspacekey_
{
    /// <summary>
    /// The table of the imports of a workspace.
    /// </summary>
    [Title("kleenestar.core:import.manage.title")]
    [Cache]
    public sealed class Table : KleeneStarRestApiTable<ImportDefinition>
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Table()
        {
        }

        /// <summary>
        /// Sorts by name unless a column was chosen.
        /// </summary>
        protected override IEnumerable<RestApiTableRow> RetrieveRows(IQuery<ImportDefinition> query, IQueryContext context, IEnumerable<RestApiTableColumn> columns, IRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.GetParameter("o")?.Value))
            {
                query = query.OrderByAsc(x => x.Name);
            }

            return base.RetrieveRows(query, context, columns, request);
        }

        /// <summary>
        /// Returns the columns.
        /// </summary>
        protected override IEnumerable<RestApiTableColumn> RetrieveDefaultColumns(IRequest request)
        {
            string Translate(string key) => I18N.Translate(request, key);

            yield return new RestApiTableColumn { Id = "name", Name = nameof(ImportDefinition.Name), Label = Translate("kleenestar.core:import.name"), Visible = true };
            yield return new RestApiTableColumn { Id = "class", Label = Translate("kleenestar.core:import.class"), Visible = true, Template = TableTemplates.Names() };
            yield return new RestApiTableColumn { Id = "source", Label = Translate("kleenestar.core:import.sourcetype"), Visible = true };
            yield return new RestApiTableColumn { Id = "schedule", Label = Translate("kleenestar.core:import.schedule"), Visible = true };
            yield return new RestApiTableColumn { Id = "next", Name = nameof(ImportDefinition.NextRun), Label = Translate("kleenestar.core:import.next"), Visible = true, Template = TableTemplates.Moments(request) };
            yield return new RestApiTableColumn { Id = "result", Label = Translate("kleenestar.core:import.run.status"), Visible = true, Template = TableTemplates.Names() };
            yield return new RestApiTableColumn { Id = "state", Label = Translate("kleenestar.core:import.state"), Visible = true, Template = TableTemplates.Names() };
        }

        /// <summary>
        /// Returns the row of an import.
        /// </summary>
        protected override RestApiTableRow CreateRow(ImportDefinition item, IEnumerable<RestApiTableColumn> columns, IQueryContext context, IRequest request)
        {
            string Translate(string key) => I18N.Translate(request, key);

            var source = CoreHub.ImportSourceManager.Get(item.SourceType);
            var run = CoreHub.ImportManager.GetRuns(item.Id, 1).FirstOrDefault();
            var cells = new Dictionary<string, RestApiTableCell>
            {
                ["name"] = new() { Content = item.Name },
                ["class"] = new() { Content = CoreHub.ClassManager.GetClass(item.ClassId) is { } @class ? new[] { TableTemplates.Class(@class) } : [] },
                ["source"] = new() { Content = Translate(source?.Name ?? item.SourceType), Icon = source is null ? null : ChoiceIcon.ClassOf(source.Icon) },
                ["schedule"] = new() { Content = ImportPages.Schedule(item, Translate, request.Culture) },
                ["next"] = new() { Content = TableTemplates.Moment(item.NextRun) },
                ["result"] = new() { Content = run is null ? [] : new[] { new RestApiTableCellChip { Text = Translate(ImportPages.StatusKey(run.Status)), Icon = ChoiceIcon.ClassOf(ImportPages.StatusIcon(run.Status)) } } },
                ["state"] = new() { Content = new[] { new RestApiTableCellChip
                {
                    Text = Translate(item.Enabled ? "kleenestar.core:import.state.active" : "kleenestar.core:import.state.disabled"),
                    Icon = ChoiceIcon.ClassOf(ChoiceIcon.State(item.Enabled ? "active" : "disabled"))
                } } }
            };

            return new RestApiTableRow
            {
                Id = item.Id.ToString(),
                Cells = [.. columns.Select(x => cells.GetValueOrDefault(x.Id) ?? new RestApiTableCell())],
                Options = ImportView.Options(item, request).Select(x => x.ToJson()),
                Icon = new IconDownload().Class,
                Uri = ImportPages.Uri<global::KleeneStar.Core.WWW.Imports._workspacekey_.Definitions._importid_.Index>(request.GetParameter<WorkspaceKeyParameter>(), item.Id)?.ToString()
            };
        }

        /// <inheritdoc cref="CreateContext"/>
        protected override IQueryContext CreateContext()
        {
            return ModelHub.CreateDbContext();
        }

        /// <summary>
        /// Returns the imports of the workspace, for its administrators.
        /// </summary>
        protected override IQueryable<ImportDefinition> RetrieveSource(IQueryContext context, IRequest request)
        {
            return ImportView.Definitions(context as KleeneStarDbContext, ImportView.Workspace(request));
        }

        /// <summary>
        /// Counts the matches.
        /// </summary>
        protected override int RetrieveTotal(IQuery<ImportDefinition> query, IQueryContext context, IRequest request)
        {
            return query.Apply(RetrieveSource(context, request)).Count();
        }

        /// <summary>
        /// Narrows by the search.
        /// </summary>
        protected override IQuery<ImportDefinition> Filter(string search, IQuery<ImportDefinition> query, IRequest request)
        {
            return string.IsNullOrWhiteSpace(search) || search == "null"
                ? query
                : query.WhereContainsIgnoreCase(x => x.Name, search);
        }

        /// <summary>
        /// Narrows by the quickfilters.
        /// </summary>
        protected override IQuery<ImportDefinition> Filter(IEnumerable<string> filters, IQuery<ImportDefinition> query, IRequest request)
        {
            return ImportView.Filter(filters, query, request);
        }
    }
}
