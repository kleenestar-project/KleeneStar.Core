using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebQuickfilter;
using System.Collections.Generic;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;
using WebExpress.WebIndex.Wql;

// The entity type Object collides with System.Object; alias it so the
// quickfilter type argument reads naturally.
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WWW.Api._1_.Objects._workspacekey_
{
    /// <summary>
    /// Quickfilter endpoint of the Scrum tab's board and backlog. Offers the personal scopes as
    /// toggleable chips - issues assigned to the caller and favorite issues - followed by the
    /// filters the users defined for the tab. The selected chip ids flow through the Scrum
    /// ViewState into the <c>f</c> query parameter the <see cref="ScrumSprintKanban"/> and
    /// <see cref="ScrumBacklog"/> endpoints apply.
    /// </summary>
    /// <remarks>
    /// Every tab keeps filters of its own: they are stored under the key of the issue overview
    /// narrowed to the tab the request names as <c>v</c>
    /// (<see cref="CustomQuickfilterSupport.TabViewKey"/>), which the tab binding adds to the
    /// addresses of the pane. The dialogs of the bar therefore write through the issue overview's
    /// endpoint with the same tab and reach the same filters.
    /// </remarks>
    [Cache]
    public sealed class ScrumSprintQuickfilter : RestApiQuickfilter<ObjectEntity>
    {
        /// <summary>The quickfilter id prefix shared by every sprint chip.</summary>
        public const string IdPrefix = "qf_";

        /// <summary>Quickfilter id of the assigned-to-me chip.</summary>
        public const string MineId = IdPrefix + "mine";

        /// <summary>Quickfilter id of the favorite chip.</summary>
        public const string FavoritesId = IdPrefix + "favorites";

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public ScrumSprintQuickfilter()
        {
        }

        /// <summary>
        /// Gets the query mode for database-backed operations.
        /// </summary>
        protected override WqlQueryMode QueryMode => WqlQueryMode.Translatable;

        /// <summary>
        /// Returns the key the filters of the Scrum tab the request names are stored under.
        /// </summary>
        /// <param name="request">The request naming the tab as <c>v</c>.</param>
        /// <returns>The key of the tab, or the key of the issue overview without a tab.</returns>
        internal static string TabViewKey(IRequest request)
        {
            return CustomQuickfilterSupport.TabViewKey(Issues._workspacekey_.Quickfilter.ViewKey, request);
        }

        /// <summary>
        /// Retrieves the sprint quickfilter options.
        /// </summary>
        /// <param name="context">The query context supplied by the quickfilter endpoint.</param>
        /// <param name="request">The request that provides the operational context.</param>
        /// <returns>The personal sprint scopes followed by the filters of the tab the caller sees.</returns>
        protected override IEnumerable<RestApiQuickfilterItem> RetrieveItems(IQueryContext context, IRequest request)
        {
            yield return new RestApiQuickfilterItem()
            {
                Id = MineId,
                Name = I18N.Translate(request, "kleenestar.core:object.kind.issues.filter.mine")
            };

            yield return new RestApiQuickfilterItem()
            {
                Id = FavoritesId,
                Name = I18N.Translate(request, "kleenestar.core:object.kind.issues.filter.favorites")
            };

            yield return global::KleeneStar.Core.WebRestApi.ObjectKindQuickfilter.PendingApproval(request);

            var workspaceKey = request?.GetParameter<WorkspaceKeyParameter>()?.Value;

            foreach (var item in CustomQuickfilterSupport.Items(TabViewKey(request), workspaceKey, request))
            {
                yield return item;
            }
        }

        /// <summary>
        /// Retrieves a filter of the tab for the edit dialog.
        /// </summary>
        /// <param name="context">The query context supplied by the quickfilter endpoint.</param>
        /// <param name="request">The request that provides the operational context.</param>
        /// <param name="id">The id of the filter.</param>
        /// <returns>The record, or null when the filter is not one of the tab's the caller sees.</returns>
        protected override object RetrieveItem(IQueryContext context, IRequest request, string id)
        {
            return CustomQuickfilterSupport.Read(id, TabViewKey(request), request);
        }

        /// <summary>
        /// Stores a filter the user defined for the tab.
        /// </summary>
        /// <param name="context">The query context supplied by the quickfilter endpoint.</param>
        /// <param name="request">The request that identifies the workspace, the tab and the caller.</param>
        /// <param name="payload">The filter values supplied by the dialog.</param>
        /// <returns>The stored filter, or null without a name, an expression or a signed-in caller.</returns>
        protected override RestApiQuickfilterItem CreateItem(IQueryContext context, IRequest request, RestApiQuickfilterPayload payload)
        {
            var workspaceKey = request?.GetParameter<WorkspaceKeyParameter>()?.Value;

            return CustomQuickfilterSupport.Create<ObjectEntity>(payload, TabViewKey(request), workspaceKey, request);
        }

        /// <summary>
        /// Changes a filter of the tab: its author, or for a shared filter whoever may arrange
        /// the tabs.
        /// </summary>
        /// <param name="context">The query context supplied by the quickfilter endpoint.</param>
        /// <param name="request">The request that provides the operational context.</param>
        /// <param name="payload">The filter values supplied by the dialog.</param>
        /// <returns>The changed filter, or null when it is not the caller's to change.</returns>
        protected override RestApiQuickfilterItem UpdateItem(IQueryContext context, IRequest request, RestApiQuickfilterPayload payload)
        {
            return CustomQuickfilterSupport.Update<ObjectEntity>(payload, TabViewKey(request), request, global::KleeneStar.Core.WebRestApi.ObjectViewTabs.MayArrange);
        }

        /// <summary>
        /// Removes a filter of the tab: its author, or for a shared filter whoever may arrange
        /// the tabs.
        /// </summary>
        /// <param name="context">The query context supplied by the quickfilter endpoint.</param>
        /// <param name="request">The request that provides the operational context.</param>
        /// <param name="id">The id of the filter to remove.</param>
        /// <returns>True when the filter was removed.</returns>
        protected override bool DeleteItem(IQueryContext context, IRequest request, string id)
        {
            return CustomQuickfilterSupport.Delete(id, TabViewKey(request), request, global::KleeneStar.Core.WebRestApi.ObjectViewTabs.MayArrange);
        }
    }
}
