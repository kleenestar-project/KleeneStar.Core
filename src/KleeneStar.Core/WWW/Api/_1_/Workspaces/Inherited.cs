using KleeneStar.Model.Entities;
using System.Linq;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;
using WebExpress.WebUI.WebControl;

namespace KleeneStar.Core.WWW.Api._1_.Workspaces
{
    /// <summary>
    /// Provides a selection of workspaces available for inheritance.
    /// </summary>
    [Title("Workspace inheritance selection")]
    [Cache]
    public sealed class Inherited : RestApiSelection<Workspace>
    {
        /// <summary>
        /// Applies the specified filter criteria to the given query object.
        /// </summary>
        protected override IQuery<Workspace> Filter(string filter, IQuery<Workspace> query, IRequest request)
        {
            if (string.IsNullOrWhiteSpace(filter) || filter == "null")
            {
                return query;
            }

            return query.WhereContainsIgnoreCase(x => x.Name, filter);
        }

        /// <summary>
        /// Retrieves a queryable collection of workspaces.
        /// </summary>
        protected override IQueryable<RestApiSelectionItem> RetrieveItems(IQuery<Workspace> query, IQueryContext context, IRequest request)
        {
            var workspaces = CoreHub.WorkspaceManager.GetWorkspaces(global::KleeneStar.Core.WebPermission.ContentVisibility.Restrict(query), context);

            return workspaces
                .Select(x => new RestApiSelectionItem
                {
                    Id = x.Id,
                    Text = $"{x.Name} ({x.Key})",
                    Color = TypeColorSelection.Primary.ToClass()
                })
                .ToList()
                .AsQueryable();
        }
    }
}
