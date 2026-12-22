using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebControl;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using KleeneStar.Core.WebRestApi;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebUri;
using WebExpress.WebIndex.Queries;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Api._1_.Fields._classid_
{
    /// <summary>
    /// Represents a REST API table for managing fields entities, providing data retrieval 
    /// and option generation functionality for field records.
    /// </summary>
    [Title("kleenestar.core:field.table.header")]
    [Cache]
    public sealed class Table : KleeneStarRestApiTable<Model.Entities.Field>
    {
        private readonly IUri _editFormUri;
        private readonly IUri _overrideFormUri;
        private readonly IUri _copyFormUri;
        private readonly IUri _deleteFormUri;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Table()
        {
            _editFormUri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Field._fieldid_.Edit>();
            _overrideFormUri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Fields._classid_.Override>();
            _copyFormUri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Field._fieldid_.Copy>();
            _deleteFormUri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Field._fieldid_.Delete>();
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

            yield return new RestApiTableColumn()
            {
                Id = "fieldtype",
                Label = "Type",
                Visible = true,
                Template = TableTemplates.Values<Model.Entities.FieldType>(request, x => x.Text())
            };

            yield return new RestApiTableColumn()
            {
                Id = "forms",
                Label = I18N.Translate(request, "kleenestar.core:field.table.forms"),
                Visible = true,
                Template = new RestApiTableColumnTemplateNumeric()
            };

            yield return new RestApiTableColumn()
            {
                Id = "cardinality",
                Label = "Cardinality",
                Visible = false,
                Template = TableTemplates.Values<FieldCardinality>(request, x => x.Text())
            };

            yield return new RestApiTableColumn()
            {
                Id = "required",
                Label = "Required",
                Visible = false,
                Template = new RestApiTableColumnTemplateCheck()
            };

            yield return new RestApiTableColumn()
            {
                Id = "accessmodifier",
                Label = "Access",
                Visible = false,
                Template = TableTemplates.Values<Model.Entities.AccessModifier>(request, x => x.Text())
            };

            yield return new RestApiTableColumn()
            {
                Id = "state",
                Label = "State",
                Visible = false,
                Template = TableTemplates.Values<FieldState>(request, x => x.Text(), x => x.Color())
            };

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
        protected override IEnumerable<RestApiTableRow> RetrieveRows(IQuery<Model.Entities.Field> query, IQueryContext context, IEnumerable<RestApiTableColumn> columns, IRequest request)
        {
            query = ClassStructureScope.Unpaged(query, out var skip, out var take);

            var classId = request.GetParameter<ClassIdParameter>();
            var guid = Guid.TryParse(classId?.Value, out Guid id) ? id : Guid.Empty;

            var definingClasses = ClassStructureScope.Resolve(guid, CoreHub.ClassManager.GetClass);
            var classIds = definingClasses.Keys.ToArray();
            query = query.Where(x => classIds.Contains(x.ClassId));

            var effective = global::KleeneStar.Core.WebManager.ClassFields.All(guid).ToDictionary(x => x.Id);
            var placements = global::KleeneStar.Core.WebManager.FormInheritance.CountPlacements(guid);
            // an inherited field a closer class overrides by name is represented by the overriding one
            return CoreHub.FieldManager.GetFields(query, context)
                .Where(x => effective.ContainsKey(x.Id))
                .Select(x => effective[x.Id])
                .Select(x =>
                {
                    var inherited = x.ClassId != guid;
                    var editAction = CreateEditAction(x, inherited, request);

                    return new RestApiTableRow
                    {
                        Id = x.Id.ToString(),
                        Cells =
                        [
                            CreateNameCell(x.DisplayName ?? x.Name, editAction),
                            new() { Content = ProseText.ToPlainText(x.Description) },
                            new() { Content = x.FieldType.ToString() },
                            new() { Content = placements.GetValueOrDefault(x.Id).ToString() },
                            new() { Content = x.Cardinality.ToString() },
                            new() { Content = x.Required },
                            new() { Content = x.AccessModifier.ToString() },
                            new() { Content = x.State.ToString() },
                            new() { Content = definingClasses[x.ClassId].Name }
                        ],
                        Options = GetOptions(x, request, inherited, editAction).Select(o => o.ToJson()),
                        Uri = GetUri(x, request)?.ToString()
                    };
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
        protected override int RetrieveTotal(IQuery<Model.Entities.Field> query, IQueryContext context, IRequest request)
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
        protected override IQuery<Model.Entities.Field> Filter(string filter, IQuery<Model.Entities.Field> query, IRequest request)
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
        protected override IQuery<Model.Entities.Field> Filter(IEnumerable<string> filters, IQuery<Model.Entities.Field> query, IRequest request)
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
                        query = query.Where(x => x.State == FieldState.Active);
                        break;
                    case "placed":
                        var placed = PlacedFieldIds(request);
                        query = query.Where(x => placed.Contains(x.Id));
                        break;
                    default:
                        continue;
                }
            }

            return query;
        }

        /// <summary>
        /// Returns the fields that at least one form of the selected class places.
        /// </summary>
        /// <param name="request">The request carrying the class identifier.</param>
        /// <returns>The identifiers of the placed fields.</returns>
        private static Guid[] PlacedFieldIds(IRequest request)
        {
            return global::KleeneStar.Core.WebManager.FormInheritance
                .CountPlacements(ClassStructureScope.GetClassId(request))
                .Keys
                .ToArray();
        }

        /// <summary>
        /// Creates the edit action for the field in the selected class.
        /// </summary>
        /// <param name="row">The field represented by the row.</param>
        /// <param name="inherited">Whether the selected class inherits the field.</param>
        /// <param name="request">The request carrying the current route parameters.</param>
        /// <returns>The modal action, or null if the edit route is unavailable.</returns>
        private ActionModal CreateEditAction(Model.Entities.Field row, bool inherited, IRequest request)
        {
            var uri = inherited
                ? _overrideFormUri?.BindParameters(request).Add(new UriQuery("fieldid", row.Id.ToString()))
                : _editFormUri?.BindParameters(request).BindParameters(new FieldIdParameter(row.Id));

            return uri is null ? null : new ActionModal("modal-form", uri, TypeModalSize.ExtraLarge);
        }

        /// <summary>
        /// Returns the field name, a button that opens its edit dialog when available.
        /// </summary>
        /// <param name="name">The displayed field name.</param>
        /// <param name="editAction">The modal action associated with the button.</param>
        /// <returns>The table cell containing the field name.</returns>
        private static RestApiTableCell CreateNameCell(string name, ActionModal editAction)
        {
            return new RestApiTableCell { Content = name, PrimaryAction = editAction?.ToJson() };
        }

        /// <summary>
        /// Retrieves the available menu options for the field.
        /// </summary>
        /// <param name="row">
        /// The row object for which options are being retrieved. Cannot be null.
        /// </param>
        /// <param name="request">
        /// The request object containing the criteria for retrieving options. Cannot be null.
        /// </param>
        /// <param name="inherited">Whether the selected class inherits the field.</param>
        /// <param name="editAction">The edit action shared by the name button and menu.</param>
        /// <returns>The field's menu options.</returns>
        private IEnumerable<RestApiOption> GetOptions(Model.Entities.Field row, IRequest request, bool inherited, ActionModal editAction)
        {
            RestApiOptionEdit edit = editAction is null ? null : new RestApiOptionEdit(request)
            {
                Icon = new IconPen(),
                PrimaryAction = editAction
            };

            if (inherited)
            {
                if (edit is not null)
                {
                    yield return edit;
                }
                yield break;
            }

            var copyUri = _copyFormUri?
                .BindParameters(request)
                .BindParameters(new FieldIdParameter(row.Id));
            var deleteUri = _deleteFormUri?
                .BindParameters(request)
                .BindParameters(new FieldIdParameter(row.Id));


            yield return new RestApiOptionHeader(request)
            {
                Text = "webexpress.webapp:header.setting.label"
            };

            if (edit is not null)
            {
                yield return edit;
            }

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
        private static IUri GetUri(Model.Entities.Field row, IRequest request)
        {
            return null;
        }

        ///// <summary>
        ///// Returns the REST API endpoint URI associated with the specified request and workspace.
        ///// </summary>
        ///// <param name="row">
        ///// The workspace context used to determine the appropriate REST API endpoint.
        ///// </param>
        ///// <param name="request">
        ///// The request for which to retrieve the REST API endpoint.
        ///// </param>
        ///// <returns>
        ///// An object representing the URI of the REST API endpoint for the given request and workspace.
        ///// </returns>
        //public override IUri GetRestApiForInlineEdit(Class row, IRequest request)
        //{
        //    return CoreHub.GetUri<Index>()?
        //        .Add(new UriQuery("id", row.Id.ToString()));
        //}
    }
}
