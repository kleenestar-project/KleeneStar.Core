using KleeneStar.Core.WebApproval;
using KleeneStar.Core.WebControl;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;
using WebExpress.WebIndex.Wql;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Api._1_.ApprovalPolicies._workspacekey_
{
    /// <summary>
    /// The list of the approval policies of a workspace, the master of the overview's list view.
    /// </summary>
    /// <remarks>
    /// The items are the rows of the table (<see cref="Table"/>), searched, filtered and paged the
    /// same way.
    /// </remarks>
    [Title("kleenestar.core:approval.manage.title")]
    [Cache]
    public sealed class List : RestApiList<ApprovalPolicy>
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public List()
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
        /// Returns the policies of the workspace the request names.
        /// </summary>
        /// <param name="context">The database context.</param>
        /// <param name="request">The request naming the workspace.</param>
        /// <returns>The policies, not materialized.</returns>
        protected override IQueryable<ApprovalPolicy> RetrieveSource(IQueryContext context, IRequest request)
        {
            return ApprovalView.Policies(context as KleeneStarDbContext, ApprovalView.Workspace(request));
        }

        /// <summary>
        /// Counts the matching policies before the page is cut.
        /// </summary>
        /// <param name="query">The filtered query.</param>
        /// <param name="context">The database context.</param>
        /// <param name="request">The request.</param>
        /// <returns>The total.</returns>
        protected override int RetrieveTotal(IQuery<ApprovalPolicy> query, IQueryContext context, IRequest request)
        {
            return query.Apply(RetrieveSource(context, request)).Count();
        }

        /// <summary>
        /// Returns the items of a page, by name unless the reader chose another order.
        /// </summary>
        /// <param name="query">The query.</param>
        /// <param name="context">The database context.</param>
        /// <param name="request">The request.</param>
        /// <returns>The items.</returns>
        protected override IEnumerable<RestApiListItem> RetrieveItems(IQuery<ApprovalPolicy> query, IQueryContext context, IRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.GetParameter("o")?.Value))
            {
                query = query.OrderByAsc(x => x.Name);
            }

            return base.RetrieveItems(query, context, request);
        }

        /// <summary>
        /// Creates the item of a policy, which shows its page beside the list.
        /// </summary>
        /// <param name="item">The policy.</param>
        /// <param name="context">The database context.</param>
        /// <param name="request">The request.</param>
        /// <returns>The item, or <see langword="null"/> when there is nothing to show.</returns>
        protected override RestApiListItem CreateListItem(ApprovalPolicy item, IQueryContext context, IRequest request)
        {
            return new RestApiListItem
            {
                Id = item.Id.ToString(),
                Text = item.Name,
                Icon = new IconStamp().Class,
                Options = ApprovalView.Options(item, request).Select(x => x.ToJson()),
                PrimaryAction = new ActionMasterDetail(ListDetailControl.ControlId)
                {
                    Uri = ApprovalView.PolicyUri<global::KleeneStar.Core.WWW.ApprovalPolicies._workspacekey_.Policies._approvalpolicyid_.Preview>(item.Id, request),
                    Item = item.Id.ToString()
                }.ToJson()
            };
        }

        /// <summary>
        /// Narrows the policies by the search text.
        /// </summary>
        /// <param name="search">The search text.</param>
        /// <param name="query">The query.</param>
        /// <param name="request">The request.</param>
        /// <returns>The narrowed query.</returns>
        protected override IQuery<ApprovalPolicy> Filter(string search, IQuery<ApprovalPolicy> query, IRequest request)
        {
            return string.IsNullOrWhiteSpace(search) || search == "null"
                ? query
                : query.WhereContainsIgnoreCase(x => x.Name, search);
        }

        /// <summary>
        /// Narrows the policies by the filters of the sidebar.
        /// </summary>
        /// <param name="filters">The ids of the filters.</param>
        /// <param name="query">The query.</param>
        /// <param name="request">The request.</param>
        /// <returns>The narrowed query.</returns>
        protected override IQuery<ApprovalPolicy> Filter(IEnumerable<string> filters, IQuery<ApprovalPolicy> query, IRequest request)
        {
            return ApprovalView.Filter(filters, query);
        }
    }
}
