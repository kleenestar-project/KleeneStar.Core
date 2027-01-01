using KleeneStar.Core.WebApproval;
using KleeneStar.Core.WebControl;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;
using WebExpress.WebIndex.Wql;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Api._1_.ApprovalPolicies._workspacekey_
{
    /// <summary>
    /// The list of the approvals of a workspace, the master of the list view on the second tab.
    /// </summary>
    /// <remarks>
    /// The items are the rows of the table (<see cref="ApprovalTable"/>), searched, filtered and
    /// paged the same way.
    /// </remarks>
    [Title("kleenestar.core:approval.tab.approvals")]
    [Cache]
    public sealed class ApprovalList : RestApiList<Approval>
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public ApprovalList()
        {
        }

        /// <summary>
        /// Gets the query mode: the query runs in the database.
        /// </summary>
        protected override WqlQueryMode QueryMode => WqlQueryMode.Translatable;

        /// <summary>
        /// Creates the query context.
        /// </summary>
        /// <returns>The database context.</returns>
        protected override IQueryContext CreateContext()
        {
            return ModelHub.CreateDbContext();
        }

        /// <summary>
        /// Returns the approvals of the workspace the request names.
        /// </summary>
        /// <param name="context">The database context.</param>
        /// <param name="request">The request naming the workspace.</param>
        /// <returns>The approvals, not materialized.</returns>
        protected override IQueryable<Approval> RetrieveSource(IQueryContext context, IRequest request)
        {
            return ApprovalView.Approvals(context as KleeneStarDbContext, ApprovalView.Workspace(request));
        }

        /// <summary>
        /// Counts the matching approvals before the page is cut.
        /// </summary>
        /// <param name="query">The filtered query.</param>
        /// <param name="context">The database context.</param>
        /// <param name="request">The request.</param>
        /// <returns>The total.</returns>
        protected override int RetrieveTotal(IQuery<Approval> query, IQueryContext context, IRequest request)
        {
            return query.Apply(RetrieveSource(context, request)).Count();
        }

        /// <summary>
        /// Returns the items of a page, the latest first unless the reader chose another order.
        /// </summary>
        /// <param name="query">The query.</param>
        /// <param name="context">The database context.</param>
        /// <param name="request">The request.</param>
        /// <returns>The items.</returns>
        protected override IEnumerable<RestApiListItem> RetrieveItems(IQuery<Approval> query, IQueryContext context, IRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.GetParameter("o")?.Value))
            {
                query = query.OrderByDesc(x => x.Requested);
            }

            return base.RetrieveItems(query, context, request);
        }

        /// <summary>
        /// Creates the item of an approval, which shows its page beside the list.
        /// </summary>
        /// <param name="item">The approval.</param>
        /// <param name="context">The database context.</param>
        /// <param name="request">The request.</param>
        /// <returns>The item, or <see langword="null"/> when there is nothing to show.</returns>
        protected override RestApiListItem CreateListItem(Approval item, IQueryContext context, IRequest request)
        {
            var @object = CoreHub.ObjectManager.GetObject(item.ObjectId);

            return @object is null ? null : new RestApiListItem
            {
                Id = item.Id.ToString(),
                Text = $"{@object.Key} · {item.PolicyName}",
                Icon = (ApprovalView.IconOf(item.State) as Icon)?.Class,
                Options = ApprovalView.Options(item, @object, request).Select(x => x.ToJson()),
                PrimaryAction = new ActionMasterDetail(ListDetailControl.ControlId)
                {
                    Uri = ApprovalView.ApprovalUri<global::KleeneStar.Core.WWW.Approvals._approvalid_.Preview>(item.Id),
                    Item = item.Id.ToString()
                }.ToJson()
            };
        }

        /// <summary>
        /// Narrows the approvals by the search text.
        /// </summary>
        /// <param name="search">The search text.</param>
        /// <param name="query">The query.</param>
        /// <param name="request">The request.</param>
        /// <returns>The narrowed query.</returns>
        protected override IQuery<Approval> Filter(string search, IQuery<Approval> query, IRequest request)
        {
            return ApprovalView.Search(search, query, request);
        }

        /// <summary>
        /// Narrows the approvals by the filters of the sidebar.
        /// </summary>
        /// <param name="filters">The ids of the filters.</param>
        /// <param name="query">The query.</param>
        /// <param name="request">The request.</param>
        /// <returns>The narrowed query.</returns>
        protected override IQuery<Approval> Filter(IEnumerable<string> filters, IQuery<Approval> query, IRequest request)
        {
            return ApprovalView.Filter(filters, query, request);
        }
    }
}
