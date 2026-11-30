using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebParameter;
using KleeneStar.Model;
using KleeneStar.Core.WebRestApi;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebUri;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebIndex.Queries;
using WebExpress.WebUI.WebControl;
using WebExpress.WebIndex.Wql;

namespace KleeneStar.Core.WWW.Api._1_.Classes._workspacekey_
{
    /// <summary>
    /// Provides a REST API list of classes within a specific workspace and enables
    /// filtering, retrieving, and managing class objects through API requests.
    /// </summary>
    [Title("kleenestar.core:class.list.header")]
    [Cache]
    public sealed class List : RestApiList<Model.Entities.Class>
    {
        private readonly ConditionalWeakTable<IQueryContext, IReadOnlyList<ClassNode>> _forests = new();
        private readonly IUri _editFormUri;
        private readonly IUri _cloneFormUri;
        private readonly IUri _deleteFormUri;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public List()
        {
            _editFormUri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Workspaces._workspacekey_.Edit>();
            _cloneFormUri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Workspaces._workspacekey_.Clone>();
            _deleteFormUri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Workspaces._workspacekey_.Delete>();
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
        /// Returns how a WQL statement is turned into a query: translatable, because the
        /// query runs against the database.
        /// </summary>
        protected override WqlQueryMode QueryMode => WqlQueryMode.Translatable;

        /// <summary>
        /// Retrieves a collection of tile items representing classes that match the 
        /// specified query and workspace context.
        /// </summary>
        /// <param name="query">
        /// The query used to filter classes. The query is further constrained to the 
        /// workspace identified by the request parameters.
        /// </param>
        /// <param name="context">
        /// The context for the query execution, providing additional information or 
        /// services required to process the query.
        /// </param>
        /// <param name="request">
        /// The current API request, used to extract workspace identification 
        /// parameters.
        /// </param>
        /// <returns>
        /// An enumerable collection of list items representing the classes that 
        /// satisfy the query and belong to the specified workspace. The collection 
        /// is empty if no matching classes are found.
        /// </returns>
        protected override IEnumerable<RestApiListItem> RetrieveItems(IQuery<Model.Entities.Class> query, IQueryContext context, IRequest request)
        {
            return GetForest(query, context, request)
                .Skip(query.Skip ?? 0)
                .Take(query.Take ?? int.MaxValue)
                .Select(node => ToItem(node, request));
        }

        /// <summary>
        /// Counts top-level classes so each page contains complete branches.
        /// </summary>
        /// <param name="query">The filtered class query before paging.</param>
        /// <param name="context">The query context shared by counting and retrieval.</param>
        /// <param name="request">The request that identifies the workspace.</param>
        /// <returns>The number of roots in the filtered list.</returns>
        protected override int RetrieveTotal(IQuery<Model.Entities.Class> query, IQueryContext context, IRequest request)
        {
            return GetForest(query, context, request).Count;
        }

        /// <summary>
        /// Loads the filtered workspace class hierarchy once for the current request.
        /// </summary>
        /// <param name="query">The filtered class query.</param>
        /// <param name="context">The query context for this list request.</param>
        /// <param name="request">The request that identifies the workspace.</param>
        /// <returns>The roots ordered by class name with their visible children.</returns>
        private IReadOnlyList<ClassNode> GetForest(IQuery<Model.Entities.Class> query, IQueryContext context, IRequest request)
        {
            return _forests.GetValue(context, _ =>
            {
                var workspace = CoreHub.WorkspaceManager.GetWorkspaceByKey(request.GetParameter<WorkspaceKeyParameter>()?.Value);
                if (workspace is null)
                {
                    return [];
                }

                var classes = CoreHub.ClassManager
                    .GetClasses(query.WhereEquals(x => x.WorkspaceId, workspace.Id), context)
                    .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(x => x.Id)
                    .ToList();
                return ClassForest.Build(classes);
            });
        }

        /// <summary>
        /// Projects a class branch into selectable master-detail items.
        /// </summary>
        /// <param name="node">The class and its child nodes.</param>
        /// <param name="request">The request used to bind detail page addresses.</param>
        /// <returns>The list item and its nested items.</returns>
        private static RestApiListItem ToItem(ClassNode node, IRequest request)
        {
            var item = node.Class;
            return new RestApiListItem
            {
                Id = item.Id.ToString(),
                Text = item.Name,
                Image = item.Icon?.Uri?.ToString(),
                PrimaryAction = new ActionMasterDetail(ListDetailControl.ControlId)
                {
                    Uri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Class._classid_.Index>()
                        .BindParameters(new ClassIdParameter(item.Id))
                        .BindParameters(request)
                        .Add(new UriQuery(global::KleeneStar.Core.WWW.Class._classid_.Index.PreviewParameter, "1")),
                    Item = item.Id.ToString()
                }.ToJson(),
                Children = node.Children.Count == 0 ? null : [.. node.Children.Select(child => ToItem(child, request))]
            };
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

            query = query.WhereContainsIgnoreCase
            (
                x => x.Name, filter
            );

            //if (request.GetParameter<CategoryParameter>() is Parameter category)
            //{
            //    query = query.WhereContainsIgnoreCase
            //    (
            //        x => x.Categories.Select(x => x.Name),
            //        category.Value
            //    );
            //}

            return query;
        }

        /// <summary>
        /// Applies the quickfilter identifiers the view's filter binding carries - the object
        /// type the sidebar picked and the state quick filters.
        /// </summary>
        /// <param name="filters">
        /// A collection of filter identifiers.
        /// </param>
        /// <param name="query">
        /// The query object to which the filters will be applied.
        /// </param>
        /// <param name="request">
        /// The request that provides the operational context.
        /// </param>
        /// <returns>
        /// A query representing the filtered set of classes.
        /// </returns>
        protected override IQuery<Model.Entities.Class> Filter(IEnumerable<string> filters, IQuery<Model.Entities.Class> query, IRequest request)
        {
            query = ClassKindFilter.Apply(filters, query);

            if (filters?.Any(f => string.Equals(f, "qf_active", StringComparison.OrdinalIgnoreCase)) == true)
            {
                query = query.Where(x => x.State == Model.Entities.ClassState.Active);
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
        private static IEnumerable<RestApiOption> GetOptions(Model.Entities.Class row, IRequest request)
        {
            //var editUri = _editFormUri?
            //    .SetParameters(new KeyParameter(row.Key));
            //var cloneUri = _cloneFormUri?
            //    .SetParameters(new KeyParameter(row.Key));
            //var deleteUri = _deleteFormUri?
            //    .SetParameters(new KeyParameter(row.Key));

            //yield return new RestApiOptionHeader(request)
            //{
            //    Text = "webexpress.webapp:header.setting.label"
            //};

            //yield return new RestApiOptionEdit(request)
            //{
            //    PrimaryAction = new ActionModal("modal-form", editUri, TypeModalSize.ExtraLarge)
            //};

            //yield return new RestApiOptionClone(request)
            //{
            //    PrimaryAction = new ActionModal("modal-form", cloneUri, TypeModalSize.ExtraLarge)
            //};

            //yield return new RestApiOptionCustom(request)
            //{
            //    Uri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Workspaces._key_.Classes.Index>()?
            //        .SetParameters
            //        (
            //            new KeyParameter(row.Key)
            //        ),
            //    Text = I18N.Translate(request, "kleenestar.core:class.manage.label"),
            //    Icon = new IconBoxesStacked().Class

            //};

            yield return new RestApiOptionSeparator(request);
            //yield return new RestApiOptionDelete(request)
            //{
            //    PrimaryAction = new ActionModal("modal-form", cloneUri, TypeModalSize.Small)
            //};
        }

    }
}
