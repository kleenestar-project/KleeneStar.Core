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
    /// The table of the approvals of the objects of a workspace, on the second tab of the approval
    /// pages (<c>/approvalpolicies/{workspacekey}/approvals</c>).
    /// </summary>
    /// <remarks>
    /// An approval is listed only with an object the caller may read. A click opens the approval;
    /// its menu also decides or withdraws it, as the caller may.
    /// </remarks>
    [Title("kleenestar.core:approval.tab.approvals")]
    [Cache]
    public sealed class ApprovalTable : KleeneStarRestApiTable<Approval>
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public ApprovalTable()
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
        /// Returns the rows of a page, the latest first unless the reader chose another order.
        /// </summary>
        /// <param name="query">The query.</param>
        /// <param name="context">The database context.</param>
        /// <param name="columns">The columns.</param>
        /// <param name="request">The request.</param>
        /// <returns>The rows.</returns>
        protected override IEnumerable<RestApiTableRow> RetrieveRows(IQuery<Approval> query, IQueryContext context, IEnumerable<RestApiTableColumn> columns, IRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.GetParameter("o")?.Value))
            {
                query = query.OrderByDesc(x => x.Requested);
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
            yield return new RestApiTableColumn { Id = "object", Label = I18N.Translate(request, "kleenestar.core:approval.column.object"), Visible = true };
            yield return new RestApiTableColumn { Id = "policy", Name = nameof(Approval.PolicyName), Label = I18N.Translate(request, "kleenestar.core:approval.policy.title"), Visible = true };
            yield return new RestApiTableColumn { Id = "state", Name = nameof(Approval.State), Label = I18N.Translate(request, "kleenestar.core:approval.policy.state"), Visible = true, Template = TableTemplates.Values<ApprovalState>
            (
                request,
                ApprovalView.StateKey,
                x => ApprovalView.ColorOf(x).ToString().ToLowerInvariant()
            ) };
            yield return new RestApiTableColumn { Id = "step", Label = I18N.Translate(request, "kleenestar.core:approval.column.step"), Visible = true };
            yield return new RestApiTableColumn { Id = "due", Label = I18N.Translate(request, "kleenestar.core:approval.column.due"), Visible = true, Template = TableTemplates.Moments(request) };
            yield return new RestApiTableColumn { Id = "requestedby", Label = I18N.Translate(request, "kleenestar.core:approval.column.requestedby"), Visible = true, Template = new RestApiTableColumnTemplateAvatar() };
            yield return new RestApiTableColumn { Id = "requested", Name = nameof(Approval.Requested), Label = I18N.Translate(request, "kleenestar.core:approval.column.requested"), Visible = true, Template = TableTemplates.Moments(request) };
        }

        /// <summary>
        /// Creates the row of an approval.
        /// </summary>
        /// <param name="item">The approval.</param>
        /// <param name="columns">The columns, in their order.</param>
        /// <param name="context">The database context.</param>
        /// <param name="request">The request.</param>
        /// <returns>The row, or <see langword="null"/> when there is nothing to show.</returns>
        protected override RestApiTableRow CreateRow(Approval item, IEnumerable<RestApiTableColumn> columns, IQueryContext context, IRequest request)
        {
            var @object = CoreHub.ObjectManager.GetObject(item.ObjectId);

            if (@object is null)
            {
                return null;
            }

            var steps = ApprovalSteps.Of(item);
            var step = ApprovalView.CurrentStep(item);
            var due = ApprovalView.DueOf(item);
            var overdue = ApprovalView.IsOverdue(item);
            var cells = new Dictionary<string, RestApiTableCell>
            {
                ["object"] = new() { Content = $"{@object.Key} · {@object.Summary}" },
                ["policy"] = new() { Content = item.PolicyName },
                ["state"] = new() { Content = item.State.ToString() },
                ["step"] = new() { Content = step is null ? string.Empty : $"{item.CurrentStep + 1}/{steps.Count} {step.Name}" },
                ["due"] = due is null ? new() : new()
                {
                    Content = TableTemplates.Moment(due),
                    Icon = overdue ? new IconTriangleExclamation().Class : new IconClock().Class,
                    Class = overdue ? "text-danger" : null
                },
                ["requestedby"] = new() { Content = item.RequestedById == System.Guid.Empty ? string.Empty : TableTemplates.Person(CoreHub.IdentityManager.GetIdentity(item.RequestedById)) },
                ["requested"] = new() { Content = TableTemplates.Moment(item.Requested), Icon = new IconClock().Class }
            };

            return new RestApiTableRow
            {
                Id = item.Id.ToString(),
                Cells = [.. columns.Select(x => cells.GetValueOrDefault(x.Id) ?? new RestApiTableCell())],
                Options = ApprovalView.Options(item, @object, request).Select(x => x.ToJson()),
                Uri = ApprovalView.ApprovalUri<global::KleeneStar.Core.WWW.Approvals._approvalid_.Index>(item.Id)?.ToString()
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
