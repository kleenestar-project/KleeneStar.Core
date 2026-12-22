using KleeneStar.Core.WebParameter;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using KleeneStar.Core.WebRestApi;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebUri;
using WebExpress.WebIndex.Queries;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Api._1_.Slas._classid_
{
    /// <summary>
    /// Backs the SLA-policy table view: emits the columns, rows and per-row options
    /// (edit/copy/delete) used by the SLA overview page.
    /// </summary>
    [Title("kleenestar.core:sla.table.header")]
    [Cache]
    public sealed class Table : KleeneStarRestApiTable<SlaPolicy>
    {
        private readonly IUri _editFormUri;
        private readonly IUri _copyFormUri;
        private readonly IUri _deleteFormUri;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Table()
        {
            _editFormUri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Sla._slaid_.Edit>();
            _copyFormUri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Sla._slaid_.Copy>();
            _deleteFormUri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Sla._slaid_.Delete>();
        }

        /// <summary>
        /// Creates a new instance of an object that implements the IQueryContext interface.
        /// </summary>
        /// <returns>
        /// An IQueryContext instance that can be used to execute queries.
        /// </returns>
        protected override IQueryContext CreateContext()
        {
            return ModelHub.CreateDbContext();
        }

        /// <summary>
        /// Retrieves the collection of columns for the specified REST API request.
        /// </summary>
        /// <param name="request">
        /// The request for which to retrieve the table columns. Cannot be null.
        /// </param>
        /// <returns>
        /// An enumerable collection of columns associated with the specified request. The 
        /// collection may be empty if no columns are available.
        /// </returns>
        protected override IEnumerable<RestApiTableColumn> RetrieveDefaultColumns(IRequest request)
        {
            yield return new RestApiTableColumn { Id = "name", Label = "Name", Visible = true };
            yield return new RestApiTableColumn { Id = "priority", Label = "Priority", Visible = true, Template = TableTemplates.Values<SlaPriority>
            (
                request,
                x => $"kleenestar.core:sla.priority.{x.ToString().ToLowerInvariant()}.label",
                x => x switch
                {
                    SlaPriority.Critical => "danger",
                    SlaPriority.High => "warning",
                    SlaPriority.Medium => "info",
                    _ => "secondary"
                }
            ) };
            yield return new RestApiTableColumn { Id = "calendar", Label = "Calendar", Visible = true };
            yield return new RestApiTableColumn { Id = "state", Label = "State", Visible = true, Template = TableTemplates.Values<SlaPolicyState>(request, x => x.Text(), x => x.Color()) };
            yield return new RestApiTableColumn { Id = "targets", Label = "Targets", Visible = true, Template = new RestApiTableColumnTemplateNumeric() };
            yield return new RestApiTableColumn { Id = "updated", Label = "Updated", Visible = false, Template = TableTemplates.Moments(request) };

            yield return new RestApiTableColumn()
            {
                Id = "definingclass",
                Label = I18N.Translate(request, "kleenestar.core:class.structure.definingclass"),
                Visible = true,
                Template = ClassStructureScope.DefiningClassTemplate()
            };
        }

        /// <summary>
        /// Retrieves a collection of table rows that match the specified query 
        /// and context.
        /// </summary>
        /// <param name="query">
        /// The query that defines the criteria for selecting table rows.
        /// </param>
        /// <param name="context">
        /// The context in which the query is executed, providing additional 
        /// information or constraints.
        /// </param>
        /// <param name="columns">
        /// The collection of columns to include in the result set. Only the specified 
        /// columns will be present in the returned rows.
        /// </param>
        /// <param name="request">
        /// The request object containing metadata or parameters relevant to the 
        /// retrieval operation.
        /// </param>
        /// <returns>
        /// An enumerable collection of table rows that satisfy the query and context. 
        /// The collection may be empty if no rows match the criteria.
        /// </returns>
        protected override IEnumerable<RestApiTableRow> RetrieveRows(IQuery<SlaPolicy> query, IQueryContext context, IEnumerable<RestApiTableColumn> columns, IRequest request)
        {
            query = ClassStructureScope.Unpaged(query, out var skip, out var take);

            var classId = request.GetParameter<ClassIdParameter>();
            var guid = Guid.TryParse(classId?.Value, out var id) ? id : Guid.Empty;

            var definingClasses = ClassStructureScope.Resolve(guid, CoreHub.ClassManager.GetClass);
            var classIds = definingClasses.Keys.ToArray();
            query = query.Where(x => classIds.Contains(x.ClassId));

            return CoreHub.SlaManager.GetSlas(query, context)
                .Select(x => new RestApiTableRow
                {
                    Id = x.Id.ToString(),
                    Cells =
                    [
                        new RestApiTableCell { Content = x.Name },
                        new RestApiTableCell { Content = x.Priority.ToString() },
                        new RestApiTableCell { Content = x.Calendar?.Name },
                        new RestApiTableCell { Content = x.State.ToString() },
                        new RestApiTableCell { Content = (x.Targets?.Count ?? 0).ToString() },
                        new RestApiTableCell { Content = TableTemplates.Moment(x.Updated) },
                        new() { Content = definingClasses[x.ClassId].Name }
                    ],
                    Options = x.ClassId == guid ? GetOptions(x, request).Select(o => o.ToJson()) : [],
                    Uri = GetUri(x, request)?.ToString()
                })
                .Page(skip, take, RetrieveDefaultColumns(request), columns, request);
        }

        /// <summary>
        /// Counts the rows of the table, so the pager offers every page.
        /// </summary>
        /// <param name="query">The filtered query before paging.</param>
        /// <param name="context">The query context shared with the row retrieval.</param>
        /// <param name="request">The request naming the class.</param>
        /// <returns>The number of rows.</returns>
        protected override int RetrieveTotal(IQuery<SlaPolicy> query, IQueryContext context, IRequest request)
        {
            return RetrieveRows(query, context, RetrieveDefaultColumns(request), request).Count();
        }

        /// <summary>
        /// Applies the specified filter criteria to the given query object.
        /// </summary>
        /// <param name="filter">
        /// A string representing the filter expression to apply. The format and supported 
        /// operators depend on the implementation.
        /// </param>
        /// <param name="query">
        /// The query object to which the filter will be applied.
        /// </param>
        /// <param name="request">
        /// The request that provides the operational context for resolving
        /// the appropriate REST API URI.
        /// </param>
        /// <returns>
        /// A query representing the filtered set of items that match the criteria defined by 
        /// the filter statement.
        /// </returns>
        protected override IQuery<SlaPolicy> Filter(string filter, IQuery<SlaPolicy> query, IRequest request)
        {
            if (string.IsNullOrWhiteSpace(filter) || filter == "null")
            {
                return query;
            }

            return query.WhereContainsIgnoreCase(x => x.Name, filter);
        }

        /// <summary>
        /// Applies the specified filter criteria to the given query object.
        /// </summary>
        /// <param name="filters">
        /// A collection of quickfilter identifiers that should be applied in addition to the WQL criteria.
        /// </param>
        /// <param name="query">
        /// The query object to which the filter will be applied.
        /// </param>
        /// <param name="request">
        /// The request that provides the operational context for resolving
        /// the appropriate REST API URI.
        /// </param>
        /// <returns>
        /// A query representing the filtered set of items that match the criteria defined by 
        /// the filter statement.
        /// </returns>
        protected override IQuery<SlaPolicy> Filter(IEnumerable<string> filters, IQuery<SlaPolicy> query, IRequest request)
        {
            foreach (var filter in filters.Where(f => f.StartsWith("qf_", StringComparison.OrdinalIgnoreCase)))
            {
                var key = filter[3..];

                switch (key.ToLowerInvariant())
                {
                    case "local":
                        var localClassId = ClassStructureScope.GetClassId(request);
                        query = query.Where(x => x.ClassId == localClassId);
                        break;
                    case "active":
                        query = query.Where(x => x.State == SlaPolicyState.Active);
                        break;
                    case "draft":
                        query = query.Where(x => x.State == SlaPolicyState.Draft);
                        break;
                    case "inactive":
                        query = query.Where(x => x.State == SlaPolicyState.Inactive);
                        break;
                    case "atrisk":
                        query = query.Where(x => x.Priority == SlaPriority.Critical);
                        break;
                    default:
                        continue;
                }
            }

            return query;
        }

        /// <summary>
        /// Retrieves a collection of options.
        /// </summary>
        /// <param name="row">
        /// The row object for which options are being retrieved. Cannot be null.
        /// </param>
        /// <param name="request">
        /// The request object containing the criteria for retrieving options. Cannot be null.
        /// </param>
        private IEnumerable<RestApiOption> GetOptions(SlaPolicy row, IRequest request)
        {
            var editUri = _editFormUri?
                .BindParameters(request)
                .BindParameters(new SlaIdParameter(row.Id));
            var copyUri = _copyFormUri?
                .BindParameters(request)
                .BindParameters(new SlaIdParameter(row.Id));
            var deleteUri = _deleteFormUri?
                .BindParameters(request)
                .BindParameters(new SlaIdParameter(row.Id));


            yield return new RestApiOptionHeader(request)
            {
                Text = "webexpress.webapp:header.setting.label"
            };

            yield return new RestApiOptionEdit(request)
            {
                Icon = new IconPen(),
                PrimaryAction = new ActionModal("modal-form", editUri, TypeModalSize.ExtraLarge)
            };

            yield return new RestApiOptionCopy(request)
            {
                Icon = new IconCopy(),
                PrimaryAction = new ActionModal("modal-form", copyUri, TypeModalSize.ExtraLarge)
            };

            yield return new RestApiOptionSeparator(request);

            yield return new RestApiOptionDelete(request)
            {
                Icon = new IconTrash(),
                PrimaryAction = new ActionModal("modal-form", deleteUri, TypeModalSize.Small)
            };
        }

        /// <summary>
        /// Retrieves a URI that represents the specified request within the given workspace context.
        /// </summary>
        /// <param name="row">
        /// The workspace context in which the request is evaluated. Cannot be null.
        /// </param>
        /// <param name="request">
        /// The request for which to obtain the corresponding URI. Cannot be null.
        /// </param>
        /// <returns>
        /// An object implementing <see cref="IUri"/> that represents the URI for the specified request and workspace.
        /// </returns>
        private static IUri GetUri(SlaPolicy row, IRequest request)
        {
            return null;
        }
    }
}
