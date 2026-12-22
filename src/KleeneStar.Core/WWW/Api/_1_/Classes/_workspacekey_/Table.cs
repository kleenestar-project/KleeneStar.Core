using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebPermissions;
using KleeneStar.Core.WebControl;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using KleeneStar.Core.WebFragment.Object;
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

namespace KleeneStar.Core.WWW.Api._1_.Classes._workspacekey_
{
    /// <summary>
    /// Represents a REST API table for managing class entities, providing data retrieval 
    /// and option generation functionality for class records.
    /// </summary>
    [Title("kleenestar.core:class.table.header")]
    [Cache]
    public sealed class Table : KleeneStarRestApiTable<Model.Entities.Class>
    {
        private readonly ConditionalWeakTable<IQueryContext, List<ClassNode>> _forests = new();
        private readonly IUri _editFormUri;
        private readonly IUri _copyFormUri;
        private readonly IUri _deleteFormUri;
        private readonly IUri _permissionFormUri;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Table()
        {
            _editFormUri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Class._classid_.Edit>();
            _copyFormUri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Class._classid_.Copy>();
            _deleteFormUri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Class._classid_.Delete>();
            _permissionFormUri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Class._classid_.Permission>();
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
                Id = "description",
                Label = "Description",
                Visible = true
            };

            // the object type decides in which overview the objects of a class appear, which
            // is the one fact about a class a reader scans the list for; it is drawn as a chip
            // so the four or five words the catalog knows read as a category rather than as
            // one more column of prose
            yield return new RestApiTableColumn()
            {
                Id = "kind",
                Label = I18N.Translate(request, "kleenestar.core:class.kind.label"),
                Visible = true,
                Template = new RestApiTableColumnTemplateTag()
            };

            yield return new RestApiTableColumn()
            {
                Id = "state",
                Label = "State",
                Visible = false,
                Template = TableTemplates.Values<ClassState>(request, x => x.Text(), x => x.Color())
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
        protected override IEnumerable<RestApiTableRow> RetrieveRows(IQuery<Model.Entities.Class> query, IQueryContext context, IEnumerable<RestApiTableColumn> columns, IRequest request)
        {
            var layout = columns.ToArray();
            var identityId = CoreHub.SessionManager.GetCurrentIdentityId(request);
            var actions = PermissionManager.ClassActions(identityId);

            return GetForest(query, context, request)
                .Skip(query.Skip ?? 0)
                .Take(query.Take ?? int.MaxValue)
                .Select(node => BuildRow(node, layout, request, actions));
        }

        /// <summary>
        /// Counts the roots of the filtered class hierarchy so branches stay together across pages.
        /// </summary>
        /// <param name="query">The filtered query before paging.</param>
        /// <param name="context">The query context shared with row retrieval.</param>
        /// <param name="request">The current table request.</param>
        /// <returns>The number of top-level rows.</returns>
        protected override int RetrieveTotal(IQuery<Model.Entities.Class> query, IQueryContext context, IRequest request)
        {
            return GetForest(query, context, request).Count;
        }

        /// <summary>
        /// Loads the matching classes once for the count and row projection of the current request.
        /// </summary>
        /// <param name="query">The filtered class query.</param>
        /// <param name="context">The query context created for this table request.</param>
        /// <param name="request">The request that identifies the workspace and sort order.</param>
        /// <returns>The ordered hierarchy roots with their descendants.</returns>
        private List<ClassNode> GetForest(IQuery<Model.Entities.Class> query, IQueryContext context, IRequest request)
        {
            return _forests.GetValue(context, _ =>
            {
                var workspace = CoreHub.WorkspaceManager.GetWorkspaceByKey(request.GetParameter<WorkspaceKeyParameter>()?.Value);
                if (workspace is null)
                {
                    return [];
                }

                var classes = CoreHub.ClassManager.GetClasses(query.WhereEquals(x => x.WorkspaceId, workspace.Id), context);
                var column = request.GetParameter("o")?.Value?.ToLowerInvariant() ?? "name";
                var descending = string.Equals(request.GetParameter("d")?.Value, "desc", StringComparison.OrdinalIgnoreCase);
                var comparer = StringComparer.OrdinalIgnoreCase;
                var ordered = descending
                    ? classes.OrderByDescending(x => CellText(x, column, request), comparer)
                    : classes.OrderBy(x => CellText(x, column, request), comparer);
                return ClassForest.Build(ordered.ThenBy(x => x.Name, comparer).ThenBy(x => x.Id).ToList());
            });
        }

        /// <summary>
        /// Projects a class and its descendants to rows in the active column order.
        /// </summary>
        /// <param name="node">The class hierarchy node.</param>
        /// <param name="columns">The table columns in the user's configured order.</param>
        /// <param name="request">The request used to resolve links and labels.</param>
        /// <param name="actions">The permissions for each class displayed in this response.</param>
        /// <returns>The class row with its nested rows.</returns>
        private RestApiTableRow BuildRow(ClassNode node, IReadOnlyList<RestApiTableColumn> columns, IRequest request,
            Func<Model.Entities.Class, IReadOnlySet<Type>> actions)
        {
            var row = node.Class;
            return new RestApiTableRow
            {
                Id = row.Id.ToString(),
                Cells = columns.Select(column => column.Id == "name"
                    ? new RestApiTableCell
                    {
                        Content = row.Name,
                        Uri = GetUri(row, request)?.ToString(),
                        Image = row.Icon?.Uri?.ToString()
                    }
                    : new RestApiTableCell { Content = CellText(row, column.Id, request) }),
                Options = GetOptions(row, request, actions(row)).Select(o => o.ToJson()),
                Children = node.Children.Count == 0 ? null : node.Children.Select(child => BuildRow(child, columns, request, actions))
            };
        }

        /// <summary>
        /// Returns the display text used for a class column and for sorting its rows.
        /// </summary>
        /// <param name="row">The class displayed in the row.</param>
        /// <param name="column">The column identifier.</param>
        /// <param name="request">The request used to localize the kind label.</param>
        /// <returns>The display text.</returns>
        private static string CellText(Model.Entities.Class row, string column, IRequest request)
        {
            return column switch
            {
                "description" => ProseText.ToPlainText(row.Description),
                "kind" => ResolveKindLabel(row, request),
                "state" => row.State.ToString(),
                _ => row.Name
            };
        }

        /// <summary>
        /// Resolves the chip a class is shown under in the object type column: the label of
        /// the registered kind, translated for the request, or the stored key itself when no
        /// kind of that key is registered - the key of an uninstalled add-on is still worth
        /// reading, and a blank chip would hide that the class has a type at all.
        /// </summary>
        /// <param name="row">The class.</param>
        /// <param name="request">The request, for the culture the label is written in.</param>
        /// <returns>The text of the chip.</returns>
        public static string ResolveKindLabel(Model.Entities.Class row, IRequest request)
        {
            var key = Model.Entities.ObjectKind.Normalize(row?.Kind);
            var kind = CoreHub.ObjectKindManager.GetKind(key);

            if (kind is null)
            {
                return key;
            }

            return request is null ? I18N.Translate(kind.Label) : I18N.Translate(request, kind.Label);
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
        protected override IQuery<Model.Entities.Class> Filter(string filter, IQuery<Model.Entities.Class> query, IRequest request)
        {
            if (string.IsNullOrWhiteSpace(filter) || filter == "null")
            {
                return query;
            }

            return query.WhereContainsIgnoreCase
            (
                x => x.Name, filter
            );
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
        protected override IQuery<Model.Entities.Class> Filter(IEnumerable<string> filters, IQuery<Model.Entities.Class> query, IRequest request)
        {
            // the object type the sidebar picked
            query = ClassKindFilter.Apply(filters, query);

            foreach (var filter in filters.Where(f => f.StartsWith("qf_", StringComparison.OrdinalIgnoreCase)))
            {
                var key = filter[3..];

                switch (key.ToLowerInvariant())
                {
                    case "active":
                        query = query.Where(x => x.State == ClassState.Active);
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
        /// <param name="permissions">The class actions granted directly or through the workspace.</param>
        /// <returns>The actions available for the class.</returns>
        private IEnumerable<RestApiOption> GetOptions(Model.Entities.Class row, IRequest request, IReadOnlySet<Type> permissions)
        {
            if (permissions.Count == 0)
            {
                yield break;
            }

            yield return new RestApiOptionHeader(request)
            {
                Text = "webexpress.webapp:header.setting.label"
            };

            if (permissions.Contains(typeof(ClassUpdatePermission)))
            {
                var editUri = _editFormUri?
                    .BindParameters(request)
                    .BindParameters(new ClassIdParameter(row.Id));

                yield return new RestApiOptionEdit(request)
                {
                    Icon = new IconPen(),
                    PrimaryAction = new ActionModal("modal-form", editUri, TypeModalSize.ExtraLarge)
                };
            }

            if (permissions.Contains(typeof(ClassCopyPermission)))
            {
                var copyUri = _copyFormUri?
                    .BindParameters(request)
                    .BindParameters(new ClassIdParameter(row.Id));

                yield return new RestApiOptionCopy(request)
                {
                    Icon = new IconCopy(),
                    PrimaryAction = new ActionModal("modal-form", copyUri, TypeModalSize.ExtraLarge)
                };
            }

            if (permissions.Contains(typeof(ClassManagePermissionsPermission)))
            {
                var permissionUri = _permissionFormUri?
                    .BindParameters(request)
                    .BindParameters(new ClassIdParameter(row.Id));

                yield return new RestApiOptionCustom(request)
                {
                    Text = I18N.Translate(request, "kleenestar.core:class.permission.label"),
                    Icon = new IconUserShield(),
                    PrimaryAction = new ActionModal("modal-form", permissionUri, TypeModalSize.ExtraLarge)
                };
            }

            if (permissions.Contains(typeof(ClassDeletePermission)))
            {
                var deleteUri = _deleteFormUri?
                    .BindParameters(request)
                    .BindParameters(new ClassIdParameter(row.Id));

                if (permissions.Count > 1)
                {
                    yield return new RestApiOptionSeparator(request);
                }

                yield return new RestApiOptionDelete(request)
                {
                    Icon = new IconTrash(),
                    PrimaryAction = new ActionModal("modal-form", deleteUri, TypeModalSize.Small)
                };
            }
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
        private static IUri GetUri(Model.Entities.Class row, IRequest request)
        {
            return CoreHub.GetUri<global::KleeneStar.Core.WWW.Class._classid_.Index>()?
                .BindParameters(new ClassIdParameter(row.Id))
                .BindParameters(request);
        }

        /// <summary>
        /// Returns the REST API endpoint URI associated with the specified request and workspace.
        /// </summary>
        /// <param name="row">
        /// The workspace context used to determine the appropriate REST API endpoint.
        /// </param>
        /// <param name="request">
        /// The request for which to retrieve the REST API endpoint.
        /// </param>
        /// <returns>
        /// An object representing the URI of the REST API endpoint for the given request and workspace.
        /// </returns>
        private static IUri GetRestApiForInlineEdit(Model.Entities.Class row, IRequest request)
        {
            return CoreHub.GetUri<Index>()?
                .Add(new UriQuery("id", row.Id.ToString()));
        }
    }
}
