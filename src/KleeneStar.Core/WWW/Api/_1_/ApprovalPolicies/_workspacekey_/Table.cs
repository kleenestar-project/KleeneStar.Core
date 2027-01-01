using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebApproval;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Api._1_.ApprovalPolicies._workspacekey_
{
    /// <summary>
    /// The table of the approval policies of a workspace, on the overview
    /// (<c>/approvalpolicies/{workspacekey}</c>).
    /// </summary>
    /// <remarks>
    /// A click opens the policy; its menu opens, changes and deletes it. A caller who may not
    /// administer the workspace gets no rows.
    /// </remarks>
    [Title("kleenestar.core:approval.manage.title")]
    [Cache]
    public sealed class Table : KleeneStarRestApiTable<ApprovalPolicy>
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Table()
        {
        }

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
        /// Returns the rows of a page, by name unless the reader chose another order.
        /// </summary>
        /// <param name="query">The query.</param>
        /// <param name="context">The database context.</param>
        /// <param name="columns">The columns.</param>
        /// <param name="request">The request.</param>
        /// <returns>The rows.</returns>
        protected override IEnumerable<RestApiTableRow> RetrieveRows(IQuery<ApprovalPolicy> query, IQueryContext context, IEnumerable<RestApiTableColumn> columns, IRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.GetParameter("o")?.Value))
            {
                query = query.OrderByAsc(x => x.Name);
            }

            return base.RetrieveRows(query, context, columns, request);
        }

        /// <summary>
        /// Returns the columns of the table; the name of a column is the property it sorts by.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The columns.</returns>
        protected override IEnumerable<RestApiTableColumn> RetrieveDefaultColumns(IRequest request)
        {
            yield return new RestApiTableColumn { Id = "name", Name = nameof(ApprovalPolicy.Name), Label = I18N.Translate(request, "kleenestar.core:approval.policy.name"), Visible = true };
            yield return new RestApiTableColumn { Id = "class", Label = I18N.Translate(request, "kleenestar.core:approval.policy.class"), Visible = true, Template = TableTemplates.Names() };
            yield return new RestApiTableColumn { Id = "steps", Label = I18N.Translate(request, "kleenestar.core:approval.policy.steps"), Visible = true, Template = TableTemplates.Names() };
            yield return new RestApiTableColumn { Id = "request", Label = I18N.Translate(request, "kleenestar.core:approval.policy.request"), Visible = true, Template = TableTemplates.Names() };
            yield return new RestApiTableColumn { Id = "inheritance", Label = I18N.Translate(request, "kleenestar.core:approval.policy.inheritance"), Visible = true };
            yield return new RestApiTableColumn { Id = "state", Name = nameof(ApprovalPolicy.State), Label = I18N.Translate(request, "kleenestar.core:approval.policy.state"), Visible = true, Template = TableTemplates.Values<ApprovalPolicyState>
            (
                request,
                x => $"kleenestar.core:approval.policy.state.{x.ToString().ToLowerInvariant()}",
                x => x == ApprovalPolicyState.Active ? "success" : "danger"
            ) };
            yield return new RestApiTableColumn { Id = "updated", Name = nameof(ApprovalPolicy.Updated), Label = I18N.Translate(request, "kleenestar.core:approval.policy.updated"), Visible = false, Template = TableTemplates.Moments(request) };
        }

        /// <summary>
        /// Creates the row of a policy.
        /// </summary>
        /// <param name="item">The policy.</param>
        /// <param name="columns">The columns, in their order.</param>
        /// <param name="context">The database context.</param>
        /// <param name="request">The request.</param>
        /// <returns>The row, or <see langword="null"/> when there is nothing to show.</returns>
        protected override RestApiTableRow CreateRow(ApprovalPolicy item, IEnumerable<RestApiTableColumn> columns, IQueryContext context, IRequest request)
        {
            var cells = new Dictionary<string, RestApiTableCell>
            {
                ["name"] = new() { Content = item.Name },
                ["class"] = new() { Content = CoreHub.ClassManager.GetClass(item.ClassId) is { } @class ? new[] { TableTemplates.Class(@class) } : [] },
                ["steps"] = new() { Content = ApprovalSteps.Parse(item.Steps).Select(x => x.Name).ToArray() },
                ["request"] = new() { Content = new[] { ApprovalSheet.StatusName(item.RequestStatusId) is { } status
                    ? new RestApiTableCellChip { Text = status, Icon = new IconCircleDot().Class }
                    : new RestApiTableCellChip { Text = I18N.Translate(request, "kleenestar.core:approval.policy.request.manual") } } },
                ["inheritance"] = new() { Content = ApprovalSheet.Inheritance(item, ApprovalView.Workspace(request)?.Id, request), Icon = ChoiceIcon.ClassOf(ChoiceIcon.Modifier()) },
                ["state"] = new() { Content = item.State.ToString() },
                ["updated"] = new() { Content = TableTemplates.Moment(item.Updated), Icon = new IconClock().Class }
            };

            return new RestApiTableRow
            {
                Id = item.Id.ToString(),
                Cells = [.. columns.Select(x => cells.GetValueOrDefault(x.Id) ?? new RestApiTableCell())],
                Options = ApprovalView.Options(item, request).Select(x => x.ToJson()),
                Icon = new IconStamp().Class,
                Uri = ApprovalView.PolicyUri<global::KleeneStar.Core.WWW.ApprovalPolicies._workspacekey_.Policies._approvalpolicyid_.Index>(item.Id, request)?.ToString()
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
