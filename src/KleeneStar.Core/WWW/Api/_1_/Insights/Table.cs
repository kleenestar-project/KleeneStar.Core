using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebPermission;
using KleeneStar.Core.WebPermissions;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebUri;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebIndex.Queries;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Api._1_.Insights
{
    /// <summary>
    /// Represents a REST API table for managing insight entities, providing data retrieval 
    /// and option generation functionality for insight records.
    /// </summary>
    [Title("kleenestar.core:insight.table.header")]
    [Cache]
    public sealed class Table : KleeneStarRestApiTable<Model.Entities.Insight>
    {
        private readonly IUri _editFormUri;
        private readonly IUri _copyFormUri;
        private readonly IUri _deleteFormUri;
        private readonly IUri _permissionFormUri;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Table()
        {
            _editFormUri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Insight._insightid_.Edit>();
            _copyFormUri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Insight._insightid_.Copy>();
            _deleteFormUri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Insight._insightid_.Delete>();
            _permissionFormUri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Insight._insightid_.Permission>();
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
            yield return new RestApiTableColumn()
            {
                Id = "name",
                Label = "Name",
                Visible = true
            };

            yield return new RestApiTableColumn()
            {
                Id = "query",
                Label = "Query",
                Visible = true,
                Template = new RestApiTableColumnTemplateCode()
            };

            yield return new RestApiTableColumn()
            {
                Id = "description",
                Label = "Description",
                Visible = true
            };

            yield return new RestApiTableColumn()
            {
                Id = "state",
                Label = "State",
                // an insight set to deleted is listed here only - the header menu and the
                // insight page leave it out - so the overview says which ones are in use
                Visible = true,
                Template = TableTemplates.Values<InsightState>(request, x => x.Text(), x => x.Color())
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
        protected override IEnumerable<RestApiTableRow> RetrieveRows(IQuery<Model.Entities.Insight> query, IQueryContext context, IEnumerable<RestApiTableColumn> columns, IRequest request)
        {
            // the cells follow the columns in the order they are shown, since the client pairs
            // them by position
            var order = columns?.Select(c => c.Id).ToList() ?? [];

            // one permission lookup per action for the whole page
            var caller = CoreHub.SessionManager.GetCurrentIdentityId(request);
            var permissions = CoreHub.PermissionManager;
            var noEdit = permissions.GetRefusedIds(PermissionScope.Insight, caller, typeof(InsightUpdatePermission));
            var noCopy = ContentAuthorization.MayCreateInsight(request)
                ? permissions.GetRefusedIds(PermissionScope.Insight, caller, typeof(InsightCopyPermission))
                : null;
            var noManage = permissions.GetRefusedIds(PermissionScope.Insight, caller, typeof(InsightManageProfilesPermission));
            var noDelete = permissions.GetRefusedIds(PermissionScope.Insight, caller, typeof(InsightDeletePermission));

            return CoreHub.InsightManager.GetInsights(ContentVisibility.Restrict(query), context)
                .Select(x => new RestApiTableRow
                {
                    Id = x.Id.ToString(),
                    Cells = Cells(x, order, request),
                    Options = GetOptions(x, request,
                        !noEdit.Contains(x.Id),
                        noCopy is not null && !noCopy.Contains(x.Id),
                        !noManage.Contains(x.Id),
                        !noDelete.Contains(x.Id)).Select(o => o.ToJson()),
                    Uri = GetUri(x, request)?.ToString(),
                    Image = x.Icon?.Uri?.ToString()
                });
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
        protected override IQuery<Model.Entities.Insight> Filter(string filter, IQuery<Model.Entities.Insight> query, IRequest request)
        {
            if (string.IsNullOrWhiteSpace(filter) || filter == "null")
            {
                return query;
            }

            query = query.WhereContainsIgnoreCase
            (
                x => x.Name, filter
            );

            return query;
        }

        /// <summary>
        /// Applies the specified quick filter criteria to the given query object.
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
        protected override IQuery<Model.Entities.Insight> Filter(IEnumerable<string> filters, IQuery<Model.Entities.Insight> query, IRequest request)
        {
            query = InsightCategoryFilter.Apply(filters, query);

            foreach (var filter in filters.Where(f => f.StartsWith("qf_", StringComparison.OrdinalIgnoreCase)))
            {
                var key = filter[3..];

                switch (key.ToLowerInvariant())
                {
                    case "active":
                        query = query.Where(x => x.State == InsightState.Active);
                        break;
                    default:
                        continue;
                }
            }

            return query;
        }

        /// <summary>
        /// Builds the cells of a row in the order of the columns shown.
        /// </summary>
        /// <param name="row">The insight of the row.</param>
        /// <param name="order">The ids of the columns, in the order they are shown.</param>
        /// <param name="request">The request.</param>
        /// <returns>The cells.</returns>
        private static List<RestApiTableCell> Cells(Model.Entities.Insight row, IEnumerable<string> order, IRequest request)
        {
            var cells = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase)
            {
                ["name"] = row.Name,
                ["query"] = row.Query,
                ["description"] = ProseText.ToPlainText(row.Description),
                ["state"] = row.State.ToString()
            };

            return [.. order.Select(id => new RestApiTableCell() { Content = cells.GetValueOrDefault(id) })];
        }

        /// <summary>
        /// Lists the actions the reader may perform on an insight in the overview.
        /// </summary>
        /// <param name="row">The insight displayed in the row.</param>
        /// <param name="request">The request that supplies the reader's language.</param>
        /// <param name="edit">Whether the reader may edit the insight.</param>
        /// <param name="copy">Whether the reader may copy the insight and create the copy.</param>
        /// <param name="manage">Whether the reader may administer the insight's permissions.</param>
        /// <param name="delete">Whether the reader may delete the insight.</param>
        /// <returns>The permitted menu items, or an empty sequence for a reader without actions.</returns>
        private IEnumerable<RestApiOption> GetOptions(Model.Entities.Insight row, IRequest request, bool edit, bool copy, bool manage, bool delete)
        {
            if (!edit && !copy && !manage && !delete)
            {
                yield break;
            }

            yield return new RestApiOptionHeader(request)
            {
                // the header translates its text itself
                Text = "webexpress.webapp:header.setting.label"
            };

            if (edit)
            {
                yield return new RestApiOptionEdit(request)
                {
                    PrimaryAction = Dialog(_editFormUri, row.Id)
                };
            }

            if (copy)
            {
                yield return new RestApiOptionCopy(request)
                {
                    PrimaryAction = Dialog(_copyFormUri, row.Id)
                };
            }

            if (manage)
            {
                yield return new RestApiOptionCustom(request)
                {
                    Text = I18N.Translate(request, "kleenestar.core:insight.permission.label"),
                    Icon = new IconUserShield(),
                    PrimaryAction = Dialog(_permissionFormUri, row.Id)
                };
            }

            if (delete)
            {
                if (edit || copy || manage)
                {
                    yield return new RestApiOptionSeparator(request);
                }

                yield return new RestApiOptionDelete(request)
                {
                    PrimaryAction = Dialog(_deleteFormUri, row.Id, TypeModalSize.Small)
                };
            }
        }

        /// <summary>
        /// Opens a dialog that refreshes the category list and table after a successful change.
        /// </summary>
        /// <param name="uri">The address of the dialog page.</param>
        /// <param name="id">The identifier of the insight to bind.</param>
        /// <param name="size">The size of the dialog.</param>
        /// <returns>The action for the row menu.</returns>
        private static ActionModal Dialog(IUri uri, Guid id, TypeModalSize size = TypeModalSize.ExtraLarge)
        {
            return new ActionModal("modal-form", uri?.BindParameters(new InsightIdParameter(id)), size)
            {
                SuccessAction = TypeModalSuccessAction.Reload
            };
        }

        /// <summary>
        /// Retrieves a URI that represents the specified insight.
        /// </summary>
        /// <param name="row">
        /// The insight for which to retrieve the URI. Cannot be null.
        /// </param>
        /// <param name="request">
        /// The request for which to obtain the corresponding URI. Cannot be null.
        /// </param>
        /// <returns>
        /// An object implementing <see cref="IUri"/> that represents the URI for the specified insight.
        /// </returns>
        private static IUri GetUri(Model.Entities.Insight row, IRequest request)
        {
            return CoreHub.GetUri<global::KleeneStar.Core.WWW.Insight._insightid_.Index>()?
                .BindParameters(new InsightIdParameter(row.Id));
        }
    }
}
