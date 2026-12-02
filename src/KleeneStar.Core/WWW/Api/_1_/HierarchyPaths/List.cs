using KleeneStar.Core.WebFragment.HierarchyPath;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;
using WebExpress.WebIndex.Wql;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Api._1_.HierarchyPaths
{
    /// <summary>
    /// Lists the hierarchy paths the caller defined for a view - the master side of the dialog
    /// managing them.
    /// </summary>
    /// <remarks>
    /// Only the caller's own paths are listed, because only they can be changed or removed; a
    /// path somebody else shared is offered in the chip and nowhere else. Each entry hands its
    /// edit form to the dialog's master-detail composite, and its menu offers to remove it
    /// through the confirmation dialog. The view and its context travel as <c>view</c> and
    /// <c>context</c>, like everywhere else in the dialog.
    /// </remarks>
    [Title("kleenestar.core:hierarchypath.manage.list")]
    [Cache]
    public sealed class List : RestApiList<HierarchyPath>
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public List()
        {
        }

        /// <summary>
        /// Creates the query context the paths are read in.
        /// </summary>
        /// <returns>The query context.</returns>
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
        /// Returns the caller's paths of the view, ordered as the chip offers them.
        /// </summary>
        /// <param name="query">The query criteria, carrying the search.</param>
        /// <param name="context">The query context.</param>
        /// <param name="request">The request, carrying the view and the context.</param>
        /// <returns>The paths as list items.</returns>
        protected override IEnumerable<RestApiListItem> RetrieveItems(IQuery<HierarchyPath> query, IQueryContext context, IRequest request)
        {
            var identityId = CoreHub.SessionManager.GetCurrentIdentityId(request);
            var view = request?.GetParameter("view")?.Value;
            var contextKey = request?.GetParameter("context")?.Value;
            var scope = HierarchyPathService.Query(request);
            var edit = CoreHub.GetUri<global::KleeneStar.Core.WWW.HierarchyPaths.Edit>();

            if (identityId == Guid.Empty || scope is null || edit is null)
            {
                return [];
            }

            contextKey = string.IsNullOrWhiteSpace(contextKey) || contextKey == "null" ? null : contextKey;

            var term = request?.GetParameter("q")?.Value;
            term = string.IsNullOrWhiteSpace(term) || term == "null" ? null : term.Trim();

            return [.. CoreHub.HierarchyPathManager.GetVisibleHierarchyPaths(view, contextKey, identityId)
                .Where(x => x.OwnerId == identityId)
                .Where(x => term is null || (x.Name ?? string.Empty).Contains(term, StringComparison.CurrentCultureIgnoreCase))
                .Select(x => new RestApiListItem
                {
                    Id = x.OptionId,
                    // the name is what its author typed, so it is not a translation key
                    Text = x.Name,
                    // a path shared with somebody shows it, as the chip of the others does
                    Icon = x.SharedWith?.Count > 0 ? new IconUsers().Class : new IconRoute().Class,
                    Options = Options(x, request).Select(o => o.ToJson()),
                    // the selection is handed to the composite, which keeps it and the highlight
                    PrimaryAction = new ActionMasterDetail(HierarchyPathManageFragment.MasterDetailId)
                    {
                        Uri = edit.Concat($"{scope}&id={Uri.EscapeDataString(x.OptionId)}"),
                        Item = x.OptionId
                    }.ToJson()
                })];
        }

        /// <summary>
        /// Leaves the query alone: the paths are narrowed by the typed term in
        /// <see cref="RetrieveItems"/>, after the visibility check.
        /// </summary>
        /// <param name="search">The typed term.</param>
        /// <param name="query">The query.</param>
        /// <param name="request">The request.</param>
        /// <returns>The query, unchanged.</returns>
        protected override IQuery<HierarchyPath> Filter(string search, IQuery<HierarchyPath> query, IRequest request)
        {
            return query;
        }

        /// <summary>
        /// Returns the menu of an entry: removing the path, behind a confirmation.
        /// </summary>
        /// <param name="path">The path.</param>
        /// <param name="request">The request.</param>
        /// <returns>The options.</returns>
        private static IEnumerable<RestApiOption> Options(HierarchyPath path, IRequest request)
        {
            var query = HierarchyPathService.Query(request);
            var delete = CoreHub.GetUri<global::KleeneStar.Core.WWW.HierarchyPaths.Delete>();

            if (query is null || delete is null)
            {
                yield break;
            }

            // the confirmation opens over the managing dialog in the page's form dialog
            yield return new RestApiOptionDelete(request)
            {
                Icon = new IconTrash(),
                PrimaryAction = new ActionModal("modal-form", delete.Concat($"{query}&id={Uri.EscapeDataString(path.OptionId)}"), TypeModalSize.Small)
            };
        }
    }
}
