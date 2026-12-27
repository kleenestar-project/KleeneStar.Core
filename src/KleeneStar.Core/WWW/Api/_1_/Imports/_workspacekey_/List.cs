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
    /// The list of the imports of a workspace, with the import beside it.
    /// </summary>
    [Title("kleenestar.core:import.manage.title")]
    [Cache]
    public sealed class List : RestApiList<ImportDefinition>
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public List()
        {
        }

        /// <summary>
        /// The list queries the database.
        /// </summary>
        protected override WqlQueryMode QueryMode => WqlQueryMode.Translatable;

        /// <summary>
        /// Sorts by name unless chosen otherwise.
        /// </summary>
        protected override IEnumerable<RestApiListItem> RetrieveItems(IQuery<ImportDefinition> query, IQueryContext context, IRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.GetParameter("o")?.Value))
            {
                query = query.OrderByAsc(x => x.Name);
            }

            return base.RetrieveItems(query, context, request);
        }

        /// <summary>
        /// Returns the entry of an import.
        /// </summary>
        protected override RestApiListItem CreateListItem(ImportDefinition item, IQueryContext context, IRequest request)
        {
            return new RestApiListItem
            {
                Id = item.Id.ToString(),
                Text = item.Name,
                Icon = new IconDownload().Class,
                Options = ImportView.Options(item, request).Select(x => x.ToJson()),
                PrimaryAction = new ActionMasterDetail(ListDetailControl.ControlId)
                {
                    Uri = ImportPages.Uri<global::KleeneStar.Core.WWW.Imports._workspacekey_.Definitions._importid_.Preview>(request.GetParameter<WorkspaceKeyParameter>(), item.Id),
                    Item = item.Id.ToString()
                }.ToJson()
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
