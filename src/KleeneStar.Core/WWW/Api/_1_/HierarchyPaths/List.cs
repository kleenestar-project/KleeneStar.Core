using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebFragment.HierarchyPath;
using KleeneStar.Core.WebHierarchy;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebUri;
using WebExpress.WebIndex.Queries;
using WebExpress.WebIndex.Wql;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Api._1_.HierarchyPaths
{
    /// <summary>
    /// Lists the hierarchy paths the caller may change for a view - the master side of the dialog
    /// managing them.
    /// </summary>
    /// <remarks>
    /// Listed are the caller's own paths, then those shared with them for editing; a path shared
    /// for viewing only is offered in the chip and nowhere else. Each entry hands its edit form
    /// to the dialog's master-detail composite. The menu of an own path offers to order it and to
    /// remove it through the confirmation dialog; a path somebody else owns carries no menu,
    /// because ordering and removing stay with its owner. The view and its context travel as <c>view</c> and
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
        /// Returns the paths of the view the caller may change, their own first, each group
        /// ordered as the chip offers them.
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

            var paths = CoreHub.HierarchyPathManager.GetVisibleHierarchyPaths(view, contextKey, identityId)
                .Where(x => HierarchyPathSupport.IsEditableBy(x, identityId))
                .Where(x => term is null || (x.Name ?? string.Empty).Contains(term, StringComparison.CurrentCultureIgnoreCase))
                .OrderBy(x => x.OwnerId == identityId ? 0 : 1)
                .ToList();
            var own = paths.Where(x => x.OwnerId == identityId).ToList();

            return [.. paths
                .Select(x => new RestApiListItem
                {
                    Id = x.OptionId,
                    // the name is what its author typed, so it is not a translation key
                    Text = x.Name,
                    // a path shared with somebody shows it, as the chip of the others does
                    Icon = x.SharedWith?.Count > 0 || x.SharedEditWith?.Count > 0 ? new IconUsers().Class : new IconRoute().Class,
                    Options = x.OwnerId == identityId
                        ? Options(x, own.IndexOf(x) > 0, own.IndexOf(x) < own.Count - 1, request)
                        : [],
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
        /// Returns the menu of an entry: moving the path up or down, and removing it behind a
        /// confirmation.
        /// </summary>
        /// <param name="path">The path.</param>
        /// <param name="up">Whether a path stands above it.</param>
        /// <param name="down">Whether a path stands below it.</param>
        /// <param name="request">The request.</param>
        /// <returns>The options, as the list hands them to the menu.</returns>
        private static IEnumerable<Dictionary<string, object>> Options(HierarchyPath path, bool up, bool down, IRequest request)
        {
            var query = HierarchyPathService.Query(request);
            var delete = CoreHub.GetUri<global::KleeneStar.Core.WWW.HierarchyPaths.Delete>();
            var move = CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.HierarchyPaths.Move>();

            if (query is null || delete is null)
            {
                yield break;
            }

            // the order is the one of the list and of every quickbar; both moves are always
            // listed, a move past an end disabled, so the menu keeps its shape
            if (move is not null)
            {
                yield return Move(path, "up", up, new IconArrowUp(), "kleenestar.core:order.move.up.label", move, request);
                yield return Move(path, "down", down, new IconArrowDown(), "kleenestar.core:order.move.down.label", move, request);
                yield return new RestApiOptionSeparator(request).ToJson();
            }

            // the confirmation opens over the managing dialog in the page's form dialog
            yield return new RestApiOptionDelete(request)
            {
                Icon = new IconTrash(),
                PrimaryAction = new ActionModal("modal-form", delete.Concat($"{query}&id={Uri.EscapeDataString(path.OptionId)}"), TypeModalSize.Small)
            }.ToJson();
        }

        /// <summary>
        /// Returns the option moving a path in a direction. The option of the framework knows no
        /// disabled state, the menu does (<c>disabled</c>, drawn greyed and without action), so a
        /// move past an end carries it in its json.
        /// </summary>
        /// <param name="path">The path.</param>
        /// <param name="direction">up or down.</param>
        /// <param name="enabled">Whether a path stands in that direction.</param>
        /// <param name="icon">The icon.</param>
        /// <param name="label">The label as an internationalization key.</param>
        /// <param name="move">The address of the move endpoint.</param>
        /// <param name="request">The request.</param>
        /// <returns>The option, as the list hands it to the menu.</returns>
        private static Dictionary<string, object> Move(HierarchyPath path, string direction, bool enabled, IIcon icon, string label, IUri move, IRequest request)
        {
            var json = new RestApiOptionCustom(request)
            {
                Text = I18N.Translate(request, label),
                Icon = icon,
                PrimaryAction = enabled ? new HierarchyPathMoveAction(MoveUri(move, path, direction)) : null
            }.ToJson();

            if (!enabled)
            {
                json["disabled"] = true;
            }

            return json;
        }

        /// <summary>
        /// Returns the address moving a path in a direction.
        /// </summary>
        /// <param name="move">The address of the move endpoint.</param>
        /// <param name="path">The path.</param>
        /// <param name="direction">up or down.</param>
        /// <returns>The address.</returns>
        private static IUri MoveUri(IUri move, HierarchyPath path, string direction)
        {
            // Add changes the instance it is called on, so every option gets its own copy
            return new UriEndpoint(move).Add
            (
                new UriQuery("id", path.OptionId),
                new UriQuery("direction", direction)
            );
        }
    }
}
