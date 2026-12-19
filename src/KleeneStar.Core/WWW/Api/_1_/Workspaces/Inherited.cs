using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System.Linq;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;
using WebExpress.WebIndex.Wql;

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
        /// Creates the database context the selection reads from.
        /// </summary>
        /// <returns>An IQueryContext instance that can be used to execute queries.</returns>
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
        /// Retrieves the workspaces a new workspace can inherit from: neither sealed nor
        /// private, abstract bases first.
        /// </summary>
        /// <remarks>
        /// The tenants of the new workspace are not known yet while the dialog is filled in, so
        /// a protected or internal base of another tenant is still offered; saving refuses it
        /// (<see cref="WorkspaceInheritance.Check"/>).
        /// </remarks>
        protected override IQueryable<RestApiSelectionItem> RetrieveItems(IQuery<Workspace> query, IQueryContext context, IRequest request)
        {
            var workspaces = CoreHub.WorkspaceManager.GetWorkspaces(global::KleeneStar.Core.WebPermission.ContentVisibility.Restrict(query), context)
                .Where(x => !x.Sealed && x.AccessModifier != WorkspaceAccessModifier.Private);

            return InheritedOptions.Create(workspaces, request).AsQueryable();
        }
    }
}
