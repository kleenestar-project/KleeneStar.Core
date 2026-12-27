using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebDataImport;
using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WWW.Api._1_.Imports._workspacekey_
{
    /// <summary>
    /// The table of the runs of one import (<c>?id=</c>), newest first. It is a table of its own
    /// endpoint so that the page of the import shows a run as soon as it happens.
    /// </summary>
    [Title("kleenestar.core:import.runs")]
    [Cache]
    public sealed class Runs : KleeneStarRestApiTable<ImportRun>
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Runs()
        {
        }

        /// <summary>
        /// Creates the context.
        /// </summary>
        protected override IQueryContext CreateContext()
        {
            return ModelHub.CreateDbContext();
        }

        /// <summary>
        /// Returns the runs of the import, for an administrator of its workspace.
        /// </summary>
        protected override IQueryable<ImportRun> RetrieveSource(IQueryContext context, IRequest request)
        {
            var id = JsonApi.Authorize(request, out var workspace) is null
                && JsonApi.ParseId(request.GetParameter("id")?.Value) is Guid known
                && CoreHub.ImportManager.GetImport(known)?.WorkspaceId == workspace.Id
                    ? known
                    : Guid.Empty;

            return (context as KleeneStarDbContext).ImportRuns.AsNoTracking().Where(x => x.DefinitionId == id);
        }

        /// <summary>
        /// Counts the runs.
        /// </summary>
        protected override int RetrieveTotal(IQuery<ImportRun> query, IQueryContext context, IRequest request)
        {
            return query.Apply(RetrieveSource(context, request)).Count();
        }

        /// <summary>
        /// Puts the newest run first.
        /// </summary>
        protected override IEnumerable<RestApiTableRow> RetrieveRows(IQuery<ImportRun> query, IQueryContext context, IEnumerable<RestApiTableColumn> columns, IRequest request)
        {
            return base.RetrieveRows(query.OrderByDesc(x => x.Started), context, columns, request);
        }

        /// <summary>
        /// Returns the columns.
        /// </summary>
        protected override IEnumerable<RestApiTableColumn> RetrieveDefaultColumns(IRequest request)
        {
            string Translate(string key) => I18N.Translate(request, key);

            yield return new RestApiTableColumn { Id = "started", Label = Translate("kleenestar.core:import.run.started"), Visible = true, Template = TableTemplates.Moments(request) };
            yield return new RestApiTableColumn { Id = "status", Label = Translate("kleenestar.core:import.run.status"), Visible = true, Template = TableTemplates.Names() };
            yield return new RestApiTableColumn { Id = "counts", Label = Translate("kleenestar.core:import.run.counts"), Visible = true };
            yield return new RestApiTableColumn { Id = "messages", Label = Translate("kleenestar.core:import.run.messages"), Visible = true };
        }

        /// <summary>
        /// Returns the row of a run.
        /// </summary>
        protected override RestApiTableRow CreateRow(ImportRun item, IEnumerable<RestApiTableColumn> columns, IQueryContext context, IRequest request)
        {
            string Translate(string key) => I18N.Translate(request, key);

            var cells = new Dictionary<string, RestApiTableCell>
            {
                ["started"] = new() { Content = TableTemplates.Moment(item.Started) },
                ["status"] = new() { Content = new[] { new RestApiTableCellChip
                {
                    Text = Translate(ImportPages.StatusKey(item.Status)),
                    Icon = ChoiceIcon.ClassOf(ImportPages.StatusIcon(item.Status))
                } } },
                ["counts"] = new() { Content = string.Format
                (
                    CultureInfo.InvariantCulture,
                    Translate("kleenestar.core:import.run.figures"),
                    item.Read, item.CreatedCount, item.UpdatedCount, item.Unchanged, item.Skipped, item.Failed
                ) },
                ["messages"] = new() { Content = string.Join(" · ", ImportManager.ReadLog(item.Log).Take(8).Select(x => x.Text(Translate))) }
            };

            return new RestApiTableRow
            {
                Id = item.Id.ToString(),
                Cells = [.. columns.Select(x => cells.GetValueOrDefault(x.Id) ?? new RestApiTableCell())]
            };
        }
    }
}
