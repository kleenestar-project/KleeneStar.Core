using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebQuickfilter;
using System.Collections.Generic;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;

// The entity type Object collides with System.Object; alias it so the
// quickfilter type argument reads naturally.
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WWW.Api._1_.Assets._workspacekey_
{
    /// <summary>
    /// Quickfilter endpoint of the asset overview. Offers the personal scopes as
    /// toggleable chips: favorite assets, assets assigned to the caller, assets created
    /// by the caller, and the archived history, followed by the filters the users defined
    /// for the workspace's assets. The <see cref="Table"/>, <see cref="List"/> and
    /// <see cref="Tile"/> endpoints translate the selected ids back into filters.
    /// </summary>
    /// <remarks>
    /// The user-defined filters are stored under <see cref="KanbanQuickfilter.ViewKey"/>, the
    /// key the asset endpoints read them from, so a filter defined on the list also serves the
    /// board and the other way round.
    /// </remarks>
    [Cache]
    public sealed class Quickfilter : RestApiQuickfilter<ObjectEntity>
    {
        /// <summary>
        /// The name under which the quickfilter dialogs address this bar. It differs from
        /// the key the filters are stored under (<see cref="KanbanQuickfilter.ViewKey"/>,
        /// narrowed to the tab), because the dialog writes to the endpoint the name
        /// resolves to, and only the bar served by that endpoint reloads its chips after
        /// the write.
        /// </summary>
        public const string DialogView = "assets.list";

        /// <summary>
        /// The quickfilter id prefix shared by every asset chip.
        /// </summary>
        public const string IdPrefix = "qf_";

        /// <summary>Quickfilter id of the favorite-assets chip.</summary>
        public const string FavoritesId = IdPrefix + "favorites";

        /// <summary>Quickfilter id of the assigned-to-me chip.</summary>
        public const string MineId = IdPrefix + "mine";

        /// <summary>Quickfilter id of the created-by-me chip.</summary>
        public const string CreatedId = IdPrefix + "created";

        /// <summary>Quickfilter id of the archived chip.</summary>
        public const string ArchivedId = IdPrefix + "archived";

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Quickfilter()
        {
        }

        /// <summary>
        /// Retrieves the asset quickfilter options.
        /// </summary>
        /// <param name="context">The query context (unused — the options are static).</param>
        /// <param name="request">The request that provides the operational context.</param>
        /// <returns>The personal asset scopes as quickfilter items.</returns>
        protected override IEnumerable<RestApiQuickfilterItem> RetrieveItems(IQueryContext context, IRequest request)
        {
            yield return new RestApiQuickfilterItem()
            {
                Id = FavoritesId,
                Name = I18N.Translate(request, "kleenestar.core:object.kind.assets.filter.favorites")
            };

            yield return new RestApiQuickfilterItem()
            {
                Id = MineId,
                Name = I18N.Translate(request, "kleenestar.core:object.kind.assets.filter.mine")
            };

            yield return new RestApiQuickfilterItem()
            {
                Id = CreatedId,
                Name = I18N.Translate(request, "kleenestar.core:object.kind.assets.filter.created")
            };

            yield return new RestApiQuickfilterItem()
            {
                Id = ArchivedId,
                Name = I18N.Translate(request, "kleenestar.core:object.kind.assets.filter.archived")
            };

            yield return global::KleeneStar.Core.WebRestApi.ObjectKindQuickfilter.PendingApproval(request);

            // the filters the users defined follow the ones the view ships with, so the familiar
            // chips keep their position as the personal ones come and go
            var workspaceKey = request?.GetParameter<WorkspaceKeyParameter>()?.Value;

            foreach (var item in CustomQuickfilterSupport.Items(CustomQuickfilterSupport.TabViewKey(KanbanQuickfilter.ViewKey, request), workspaceKey, request))
            {
                yield return item;
            }
        }

        /// <summary>
        /// Returns the record the edit dialog of a filter loads.
        /// </summary>
        /// <param name="context">The context in which the query is executed.</param>
        /// <param name="request">The request that provides the operational context.</param>
        /// <param name="id">The id of the filter.</param>
        /// <returns>The record, or null when the filter is not one of this view's.</returns>
        protected override object RetrieveItem(IQueryContext context, IRequest request, string id)
        {
            return CustomQuickfilterSupport.Read(id, CustomQuickfilterSupport.TabViewKey(KanbanQuickfilter.ViewKey, request), request);
        }

        /// <summary>
        /// Stores a filter the user defined in the bar's editor.
        /// </summary>
        /// <remarks>
        /// The workspace comes from the route the bar is served under, so a filter defined here
        /// belongs to this workspace's assets rather than to every workspace's.
        /// </remarks>
        /// <param name="context">The context in which the query is executed.</param>
        /// <param name="request">The request that provides the operational context.</param>
        /// <param name="payload">The values the client supplied.</param>
        /// <returns>The stored filter, or null when it carries no name or expression.</returns>
        protected override RestApiQuickfilterItem CreateItem(IQueryContext context, IRequest request, RestApiQuickfilterPayload payload)
        {
            var workspaceKey = request?.GetParameter<WorkspaceKeyParameter>()?.Value;

            return CustomQuickfilterSupport.Create<ObjectEntity>(payload, CustomQuickfilterSupport.TabViewKey(KanbanQuickfilter.ViewKey, request), workspaceKey, request);
        }

        /// <summary>
        /// Changes a filter the user defined.
        /// </summary>
        /// <param name="context">The context in which the query is executed.</param>
        /// <param name="request">The request that provides the operational context.</param>
        /// <param name="payload">The values the client supplied.</param>
        /// <returns>The changed filter, or null when the id denotes none of this view's.</returns>
        protected override RestApiQuickfilterItem UpdateItem(IQueryContext context, IRequest request, RestApiQuickfilterPayload payload)
        {
            return CustomQuickfilterSupport.Update<ObjectEntity>(payload, CustomQuickfilterSupport.TabViewKey(KanbanQuickfilter.ViewKey, request), request, global::KleeneStar.Core.WebRestApi.ObjectViewTabs.MayArrange);
        }

        /// <summary>
        /// Removes a filter the user defined.
        /// </summary>
        /// <param name="context">The context in which the query is executed.</param>
        /// <param name="request">The request that provides the operational context.</param>
        /// <param name="id">The id of the filter to remove.</param>
        /// <returns>True when the filter was removed.</returns>
        protected override bool DeleteItem(IQueryContext context, IRequest request, string id)
        {
            return CustomQuickfilterSupport.Delete(id, CustomQuickfilterSupport.TabViewKey(KanbanQuickfilter.ViewKey, request), request, global::KleeneStar.Core.WebRestApi.ObjectViewTabs.MayArrange);
        }
    }
}
