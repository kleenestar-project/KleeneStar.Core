using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Core.WebUri;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebApp.WebMessageQueue;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebEndpoint;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebPage;
using WebExpress.WebCore.WebUri;
using WebExpress.WebIndex.Queries;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebApproval
{
    /// <summary>
    /// What the approval pages of a workspace show: which policies and approvals the table and
    /// the list read, how they are filtered, what their menus offer and how the views are laid
    /// out - search above, table or list with a detail beside it, pager below.
    /// </summary>
    /// <remarks>
    /// Table and list name the same rows and menus through this class, so both say the same.
    /// The filters stand in the sidebar (<see cref="WebFragment.Approvals.ApprovalSidebarFilterFragment"/>).
    /// </remarks>
    internal static class ApprovalView
    {
        private const string FilterActive = "qf_active";
        private const string FilterDisabled = "qf_disabled";
        private const string FilterMine = "qf_mine";
        private const string FilterOverdue = "qf_overdue";
        private const string StatePrefix = "qf_";

        /// <summary>
        /// Gets the filters of the policies: id, i18n key, icon and colour.
        /// </summary>
        public static IReadOnlyList<(string Id, string Label, IIcon Icon, TypeColorText Color)> PolicyFilters { get; } =
        [
            (FilterActive, "kleenestar.core:approval.policy.state.active", new IconCircleCheck(), TypeColorText.Success),
            (FilterDisabled, "kleenestar.core:approval.policy.state.disabled", new IconCirclePause(), TypeColorText.Danger)
        ];

        /// <summary>
        /// Gets the filters of the approvals, those that wait for somebody first.
        /// </summary>
        public static IReadOnlyList<(string Id, string Label, IIcon Icon, TypeColorText Color)> ApprovalFilters { get; } =
        [
            (FilterMine, "kleenestar.core:approval.filter.mine", new IconUserCheck(), TypeColorText.Primary),
            (FilterOverdue, "kleenestar.core:approval.filter.overdue", new IconTriangleExclamation(), TypeColorText.Danger),
            .. Enum.GetValues<ApprovalState>().Select(x => ($"{StatePrefix}{x.ToString().ToLowerInvariant()}", StateKey(x), IconOf(x), ColorOf(x)))
        ];

        /// <summary>
        /// Returns the workspace a request names, when the caller may administer it.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The workspace, or <see langword="null"/>.</returns>
        public static Workspace Workspace(IRequest request)
        {
            return request is not null && JsonApi.Authorize(request, out var workspace) is null ? workspace : null;
        }

        /// <summary>
        /// Returns the policies of a workspace, the inherited ones included.
        /// </summary>
        /// <param name="context">The database context.</param>
        /// <param name="workspace">The workspace, or <see langword="null"/> for none.</param>
        /// <returns>The policies, not materialized.</returns>
        public static IQueryable<ApprovalPolicy> Policies(KleeneStarDbContext context, Workspace workspace)
        {
            if (context is null || workspace is null)
            {
                return Enumerable.Empty<ApprovalPolicy>().AsQueryable();
            }

            var ids = CoreHub.ApprovalManager.GetReachingPolicies(workspace.Id).Select(x => x.Id).ToList();

            return context.ApprovalPolicies.AsNoTracking().Where(x => ids.Contains(x.Id));
        }

        /// <summary>
        /// Returns the approvals of the objects of a workspace the caller may read: an approval
        /// is hidden with its object.
        /// </summary>
        /// <param name="context">The database context.</param>
        /// <param name="workspace">The workspace, or <see langword="null"/> for none.</param>
        /// <returns>The approvals with their decisions, not materialized.</returns>
        public static IQueryable<Approval> Approvals(KleeneStarDbContext context, Workspace workspace)
        {
            if (context is null || workspace is null)
            {
                return Enumerable.Empty<Approval>().AsQueryable();
            }

            var id = workspace.Id;

            return Readable(context.Approvals
                .AsNoTracking()
                .Include(x => x.Decisions)
                .Where(x => context.Objects.Any(o => o.Id == x.ObjectId && o.WorkspaceId == id)));
        }

        /// <summary>
        /// Returns the approvals under a policy, in every workspace it reaches, the caller may read.
        /// </summary>
        /// <param name="context">The database context.</param>
        /// <param name="policy">The policy.</param>
        /// <returns>The approvals with their decisions, not materialized.</returns>
        public static IQueryable<Approval> Approvals(KleeneStarDbContext context, ApprovalPolicy policy)
        {
            var id = policy.Id;

            return Readable(context.Approvals.AsNoTracking().Include(x => x.Decisions).Where(x => x.PolicyId == id));
        }

        /// <summary>
        /// Leaves out the approvals of objects the caller may not read.
        /// </summary>
        /// <param name="approvals">The approvals.</param>
        /// <returns>The approvals, not materialized.</returns>
        private static IQueryable<Approval> Readable(IQueryable<Approval> approvals)
        {
            var all = approvals.Select(x => x.ObjectId).Distinct().ToList();

            if (all.Count == 0)
            {
                return approvals;
            }

            var readable = CoreHub.ObjectManager.GetObjectIds(new Query<ObjectEntity>().Where(x => all.Contains(x.Id))).ToHashSet();
            var hidden = all.Where(x => !readable.Contains(x)).ToList();

            return hidden.Count == 0 ? approvals : approvals.Where(x => !hidden.Contains(x.ObjectId));
        }

        /// <summary>
        /// Narrows policies by the filters a request names.
        /// </summary>
        /// <param name="filters">The ids of the filters.</param>
        /// <param name="query">The query.</param>
        /// <returns>The narrowed query.</returns>
        public static IQuery<ApprovalPolicy> Filter(IEnumerable<string> filters, IQuery<ApprovalPolicy> query)
        {
            var set = new HashSet<string>(filters ?? [], StringComparer.OrdinalIgnoreCase);

            if (set.Contains(FilterActive) == set.Contains(FilterDisabled))
            {
                return query;
            }

            var state = set.Contains(FilterActive) ? ApprovalPolicyState.Active : ApprovalPolicyState.Disabled;

            return query.Where(x => x.State == state);
        }

        /// <summary>
        /// Narrows approvals by the filters a request names: a state, the overdue ones or those
        /// awaiting the caller.
        /// </summary>
        /// <param name="filters">The ids of the filters.</param>
        /// <param name="query">The query.</param>
        /// <param name="request">The request naming workspace and caller.</param>
        /// <returns>The narrowed query.</returns>
        public static IQuery<Approval> Filter(IEnumerable<string> filters, IQuery<Approval> query, IRequest request)
        {
            var set = new HashSet<string>(filters ?? [], StringComparer.OrdinalIgnoreCase);
            var states = Enum.GetValues<ApprovalState>().Where(x => set.Contains(StatePrefix + x)).ToList();

            if (states.Count > 0)
            {
                query = query.Where(x => states.Contains(x.State));
            }

            if (!set.Contains(FilterMine) && !set.Contains(FilterOverdue))
            {
                return query;
            }

            // who decides and how long a step may take is kept in the frozen steps, which only
            // the manager reads
            using var context = ModelHub.CreateDbContext();

            var callerId = CoreHub.SessionManager.GetCurrentIdentityId(request);
            var ids = Approvals(context, Workspace(request))
                .Where(x => x.State == ApprovalState.Pending)
                .ToList()
                .Where(x => !set.Contains(FilterMine) || CoreHub.ApprovalManager.IsApprover(x, callerId))
                .Where(x => !set.Contains(FilterOverdue) || IsOverdue(x))
                .Select(x => x.Id)
                .ToList();

            return query.Where(x => ids.Contains(x.Id));
        }

        /// <summary>
        /// Narrows approvals by the policy's name or the key and summary of the object.
        /// </summary>
        /// <param name="search">The search text.</param>
        /// <param name="query">The query.</param>
        /// <param name="request">The request naming the workspace.</param>
        /// <returns>The narrowed query.</returns>
        public static IQuery<Approval> Search(string search, IQuery<Approval> query, IRequest request)
        {
            if (string.IsNullOrWhiteSpace(search) || search == "null")
            {
                return query;
            }

            var id = Workspace(request)?.Id ?? Guid.Empty;
            var text = search.Trim().ToLowerInvariant();

            using var context = ModelHub.CreateDbContext();

            var objects = context.Objects
                .Where(x => x.WorkspaceId == id && ((x.Key != null && x.Key.ToLower().Contains(text)) || (x.Summary != null && x.Summary.ToLower().Contains(text))))
                .Where(x => context.Approvals.Any(a => a.ObjectId == x.Id))
                .Select(x => x.Id)
                .ToList();

            return query.Where(x => objects.Contains(x.ObjectId) || (x.PolicyName != null && x.PolicyName.ToLower().Contains(text)));
        }

        /// <summary>
        /// Returns whether the step a pending approval awaits took longer than it may.
        /// </summary>
        /// <param name="approval">The approval.</param>
        /// <returns><see langword="true"/> when it is overdue.</returns>
        public static bool IsOverdue(Approval approval)
        {
            return DueOf(approval) is DateTime due && due <= DateTime.UtcNow;
        }

        /// <summary>
        /// Returns when the step a pending approval awaits is due.
        /// </summary>
        /// <param name="approval">The approval.</param>
        /// <returns>The moment (UTC), or <see langword="null"/> without a deadline.</returns>
        public static DateTime? DueOf(Approval approval)
        {
            return CurrentStep(approval)?.DueHours is int hours ? approval.StepStarted.AddHours(hours) : null;
        }

        /// <summary>
        /// Returns the step a pending approval awaits.
        /// </summary>
        /// <param name="approval">The approval.</param>
        /// <returns>The step, or <see langword="null"/>.</returns>
        public static ApprovalStep CurrentStep(Approval approval)
        {
            return approval is { State: ApprovalState.Pending } ? ApprovalSteps.Of(approval).ElementAtOrDefault(approval.CurrentStep) : null;
        }

        /// <summary>
        /// Returns the i18n key of a state.
        /// </summary>
        /// <param name="state">The state.</param>
        /// <returns>The key.</returns>
        public static string StateKey(ApprovalState state)
        {
            return $"kleenestar.core:approval.state.{state.ToString().ToLowerInvariant()}";
        }

        /// <summary>
        /// Returns the colour of a state, the same in the sidebar, the table and on the pages.
        /// </summary>
        /// <param name="state">The state.</param>
        /// <returns>The colour.</returns>
        public static TypeColorText ColorOf(ApprovalState state)
        {
            return state switch
            {
                ApprovalState.Approved => TypeColorText.Success,
                ApprovalState.Rejected => TypeColorText.Danger,
                ApprovalState.Pending => TypeColorText.Warning,
                _ => TypeColorText.Secondary
            };
        }

        /// <summary>
        /// Returns the icon of a state.
        /// </summary>
        /// <param name="state">The state.</param>
        /// <returns>The icon.</returns>
        public static IIcon IconOf(ApprovalState state)
        {
            return ChoiceIcon.Of(state);
        }

        /// <summary>
        /// Returns the address of a page of a policy, bound to the workspace of the request.
        /// </summary>
        /// <typeparam name="TPage">The page.</typeparam>
        /// <param name="policyId">The policy.</param>
        /// <param name="request">The request naming the workspace.</param>
        /// <returns>The address.</returns>
        public static IUri PolicyUri<TPage>(Guid policyId, IRequest request)
            where TPage : IEndpoint
        {
            return CoreHub.GetUri<TPage>()?
                .BindParameters(request.GetParameter<WorkspaceKeyParameter>())?
                .BindParameters(new ApprovalPolicyIdParameter(policyId));
        }

        /// <summary>
        /// Returns the address of a page of an approval.
        /// </summary>
        /// <typeparam name="TPage">The page.</typeparam>
        /// <param name="approvalId">The approval.</param>
        /// <returns>The address.</returns>
        public static IUri ApprovalUri<TPage>(Guid approvalId)
            where TPage : IEndpoint
        {
            return CoreHub.GetUri<TPage>()?.BindParameters(new ApprovalIdParameter(approvalId));
        }

        /// <summary>
        /// Returns the page of an object, whatever its kind.
        /// </summary>
        /// <param name="object">The object.</param>
        /// <returns>The address, or <see langword="null"/>.</returns>
        public static IUri ObjectUri(ObjectEntity @object)
        {
            return NotificationSubject.Describe(@object)?.TargetUri is { Length: > 0 } uri ? new UriEndpoint(uri) : null;
        }

        /// <summary>
        /// Returns the policies an approval of an object can be requested under: the active ones
        /// of its class without a pending approval.
        /// </summary>
        /// <param name="object">The object.</param>
        /// <returns>The policies.</returns>
        public static IReadOnlyList<ApprovalPolicy> Requestable(ObjectEntity @object)
        {
            var pending = CoreHub.ApprovalManager.GetApprovals(@object.Id)
                .Where(x => x.State == ApprovalState.Pending)
                .Select(x => x.PolicyId)
                .ToHashSet();

            return [.. CoreHub.ApprovalManager.GetPoliciesFor(@object)
                .Where(x => x.State == ApprovalPolicyState.Active && !pending.Contains(x.Id))];
        }

        /// <summary>
        /// Returns where a form goes on: the page its dialog was opened from, or a fallback when
        /// the form was opened as a page of its own.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <param name="fallback">The address of the page to go to otherwise.</param>
        /// <returns>The address.</returns>
        public static IUri Back(IRequest request, IUri fallback)
        {
            var back = ReturnAddress.Resolve(request, fallback);
            var segments = (back?.ToString() ?? string.Empty).Split('?')[0].Split('/', StringSplitOptions.RemoveEmptyEntries);

            return segments.LastOrDefault() is "add" or "edit" or "decide" or "cancel" || segments.Contains("templates") || segments.Contains("approvalrequest")
                ? fallback
                : back;
        }

        /// <summary>
        /// Returns the address of the approvals of a workspace.
        /// </summary>
        /// <param name="workspace">The workspace.</param>
        /// <returns>The address, or <see langword="null"/>.</returns>
        public static IUri ApprovalsUri(Workspace workspace)
        {
            return CoreHub.GetUri<global::KleeneStar.Core.WWW.ApprovalPolicies._workspacekey_.Approvals.Index>()?
                .BindParameters(new WorkspaceKeyParameter(workspace.Key));
        }

        /// <summary>
        /// Returns whether the page being rendered is the one of a single approval.
        /// </summary>
        /// <param name="renderContext">The context of the page.</param>
        /// <returns><see langword="true"/> on the approval page.</returns>
        public static bool IsApprovalPage(IRenderControlContext renderContext)
        {
            return string.Equals
            (
                renderContext?.PageContext?.EndpointId?.ToString(),
                typeof(global::KleeneStar.Core.WWW.Approvals._approvalid_.Index).FullName,
                StringComparison.OrdinalIgnoreCase
            );
        }

        /// <summary>
        /// Returns the trail to a page about an approval: the workspace, the object, the page.
        /// </summary>
        /// <param name="renderContext">The context of the page.</param>
        /// <param name="object">The object.</param>
        /// <param name="pages">The pages that follow the object, in their order.</param>
        /// <returns>The address the breadcrumb renders.</returns>
        public static IUri Trail(IRenderContext renderContext, ObjectEntity @object, params IUri[] pages)
        {
            var key = CoreHub.WorkspaceManager.GetWorkspace(@object.WorkspaceId)?.Key;

            return renderContext.PageContext.ApplicationContext.Route
                .Concat(new WorkspaceKeyUriPathSegmentVariable<WorkspaceKeyParameter>()
                {
                    Value = key,
                    Uri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Issues._workspacekey_.Index>()?.BindParameters(new WorkspaceKeyParameter(key))
                })
                .Concat(new ObjectKeyUriPathSegmentVariable<ObjectKeyParameter>()
                {
                    Value = @object.Key,
                    Uri = ObjectUri(@object)
                })
                .Concat([.. pages.Where(x => x is not null).Select((x, index) => (IUriPathSegment)new UriPathSegmentConstant($"page{index}") { Uri = x })])
                .ToUri();
        }

        /// <summary>
        /// Returns whether the caller may withdraw an approval: its requester, or who
        /// administers the workspace of the object.
        /// </summary>
        /// <param name="approval">The approval.</param>
        /// <param name="object">The object.</param>
        /// <param name="request">The request naming the caller.</param>
        /// <returns><see langword="true"/> when the caller may.</returns>
        public static bool MayCancel(Approval approval, ObjectEntity @object, IRequest request)
        {
            var callerId = CoreHub.SessionManager.GetCurrentIdentityId(request);

            return approval?.State == ApprovalState.Pending
                && ((callerId != Guid.Empty && callerId == approval.RequestedById) || ContentAuthorization.MayAdministerWorkspace(@object.WorkspaceId, request));
        }

        /// <summary>
        /// Returns the menu of a policy: open, change or delete it. An inherited policy is changed
        /// in its own workspace.
        /// </summary>
        /// <param name="policy">The policy.</param>
        /// <param name="request">The request.</param>
        /// <returns>The entries.</returns>
        public static IEnumerable<RestApiOption> Options(ApprovalPolicy policy, IRequest request)
        {
            yield return new RestApiOptionHeader(request)
            {
                Text = "webexpress.webapp:header.setting.label"
            };

            yield return new RestApiOptionCustom(request)
            {
                Text = I18N.Translate(request, "kleenestar.core:approval.policy.open"),
                Icon = new IconArrowUpRightFromSquare(),
                Uri = PolicyUri<global::KleeneStar.Core.WWW.ApprovalPolicies._workspacekey_.Policies._approvalpolicyid_.Index>(policy.Id, request)
            };

            if (policy.WorkspaceId != Workspace(request)?.Id)
            {
                yield break;
            }

            yield return new RestApiOptionEdit(request)
            {
                Icon = new IconPen(),
                PrimaryAction = new ActionModal("modal-form", PolicyUri<global::KleeneStar.Core.WWW.ApprovalPolicies._workspacekey_.Policies._approvalpolicyid_.Edit>(policy.Id, request), TypeModalSize.ExtraLarge)
            };

            yield return new RestApiOptionSeparator(request);
            yield return new RestApiOptionDelete(request)
            {
                Icon = new IconTrash(),
                PrimaryAction = new ActionModal("modal-form", PolicyUri<global::KleeneStar.Core.WWW.ApprovalPolicies._workspacekey_.Policies._approvalpolicyid_.Delete>(policy.Id, request), TypeModalSize.Small)
            };
        }

        /// <summary>
        /// Returns the menu of an approval: open it, decide it as an approver, withdraw it.
        /// </summary>
        /// <param name="approval">The approval with its decisions.</param>
        /// <param name="object">The object.</param>
        /// <param name="request">The request.</param>
        /// <returns>The entries.</returns>
        public static IEnumerable<RestApiOption> Options(Approval approval, ObjectEntity @object, IRequest request)
        {
            yield return new RestApiOptionHeader(request)
            {
                Text = "webexpress.webapp:header.setting.label"
            };

            yield return new RestApiOptionCustom(request)
            {
                Text = I18N.Translate(request, "kleenestar.core:approval.open"),
                Icon = new IconArrowUpRightFromSquare(),
                Uri = ApprovalUri<global::KleeneStar.Core.WWW.Approvals._approvalid_.Index>(approval.Id)
            };

            if (CoreHub.ApprovalManager.IsApprover(approval, CoreHub.SessionManager.GetCurrentIdentityId(request)))
            {
                yield return new RestApiOptionCustom(request)
                {
                    Text = I18N.Translate(request, "kleenestar.core:approval.card.decide"),
                    Icon = new IconStamp(),
                    PrimaryAction = new ActionModal("modal-form", ApprovalUri<global::KleeneStar.Core.WWW.Approvals._approvalid_.Decide>(approval.Id), TypeModalSize.Large)
                };
            }

            if (MayCancel(approval, @object, request))
            {
                yield return new RestApiOptionCustom(request)
                {
                    Text = I18N.Translate(request, "kleenestar.core:approval.card.cancel"),
                    Icon = new IconBan(),
                    PrimaryAction = new ActionModal("modal-form", ApprovalUri<global::KleeneStar.Core.WWW.Approvals._approvalid_.Cancel>(approval.Id), TypeModalSize.Small)
                };
            }
        }

        /// <summary>
        /// Returns the tabs of the pages: the policies and the approvals, the latter saying how
        /// many are pending.
        /// </summary>
        /// <param name="renderContext">The context of the page.</param>
        /// <param name="workspace">The workspace.</param>
        /// <param name="approvals">Whether the page shows the approvals rather than the policies.</param>
        /// <returns>The tabs.</returns>
        public static ControlNavigation Tabs(IRenderContext renderContext, Workspace workspace, bool approvals)
        {
            var keyParameter = renderContext.Request.GetParameter<WorkspaceKeyParameter>();
            var policiesUri = CoreHub.GetUri<global::KleeneStar.Core.WWW.ApprovalPolicies._workspacekey_.Index>()?.BindParameters(keyParameter);
            var approvalsUri = CoreHub.GetUri<global::KleeneStar.Core.WWW.ApprovalPolicies._workspacekey_.Approvals.Index>()?.BindParameters(keyParameter);

            using var context = ModelHub.CreateDbContext();

            var pending = Approvals(context, workspace).Count(x => x.State == ApprovalState.Pending);
            var label = pending == 0
                ? I18N.Translate(renderContext, "kleenestar.core:approval.tab.approvals")
                : string.Format(I18N.Translate(renderContext, "kleenestar.core:approval.tab.approvals.pending"), pending);

            return new ControlNavigation
            (
                "approval-tabs",
                new ControlNavigationItemLink("approval-tab-policies")
                {
                    Text = _ => "kleenestar.core:approval.tab.policies",
                    Icon = _ => new IconStamp(),
                    Uri = _ => policiesUri,
                    Active = _ => approvals ? TypeActive.None : TypeActive.Active
                },
                new ControlNavigationItemLink("approval-tab-approvals")
                {
                    Text = _ => label,
                    Icon = _ => pending == 0 ? new IconListCheck() : new IconHourglassHalf(),
                    Uri = _ => approvalsUri,
                    Active = _ => approvals ? TypeActive.Active : TypeActive.None
                }
            )
            {
                Layout = _ => TypeLayoutTab.Underline,
                // without a role the page indents the entries as a list in running text
                Role = _ => "list",
                Margin = _ => new PropertySpacingMargin(PropertySpacing.Space.Two, PropertySpacing.Space.None)
            };
        }

        /// <summary>
        /// Returns the view of the policies.
        /// </summary>
        /// <returns>The view.</returns>
        public static ControlView PolicyView()
        {
            return Build<
                WWW.Api._1_.ApprovalPolicies._workspacekey_.Wql,
                WWW.Api._1_.ApprovalPolicies._workspacekey_.Table,
                WWW.Api._1_.ApprovalPolicies._workspacekey_.List>("approval-policies", DataChangedNotifier.DomainName(typeof(ApprovalPolicy)));
        }

        /// <summary>
        /// Returns the view of the approvals.
        /// </summary>
        /// <returns>The view.</returns>
        public static ControlView ApprovalsView()
        {
            return Build<
                WWW.Api._1_.ApprovalPolicies._workspacekey_.ApprovalWql,
                WWW.Api._1_.ApprovalPolicies._workspacekey_.ApprovalTable,
                WWW.Api._1_.ApprovalPolicies._workspacekey_.ApprovalList>("approval-approvals", DataChangedNotifier.DomainName(typeof(Approval)));
        }

        /// <summary>
        /// Builds a view of search, table, list and pager. The parts know nothing of each other:
        /// table and list follow the search, the filters and the pager through their bindings.
        /// </summary>
        /// <typeparam name="TWql">The endpoint of the search prompt.</typeparam>
        /// <typeparam name="TTable">The endpoint of the table.</typeparam>
        /// <typeparam name="TList">The endpoint of the list.</typeparam>
        /// <param name="id">The id of the view, which the ids of its parts start with.</param>
        /// <param name="domain">The domain whose changes refresh the table.</param>
        /// <returns>The view.</returns>
        private static ControlView Build<TWql, TTable, TList>(string id, string domain)
            where TWql : IEndpoint
            where TTable : IEndpoint
            where TList : IEndpoint
        {
            var searchId = $"{id}-search";
            var pagingId = $"{id}-paging";

            // a control that writes its address as it is gets the workspace bound here
            var search = new ControlAdvancedSearch(searchId)
            {
                ServiceFactory = renderContext => DataServiceDescriptor.QueryData(CoreHub.GetUri<TWql>()?.BindParameters(renderContext.Request)?.ToString())
            };

            IBinding Bind(IRenderControlContext _) => new Binding()
                .Add(new BindSearch() { Source = searchId })
                .Add(new BindQuickbar())
                .Add(new BindPaging() { Source = pagingId });

            var table = new ControlDataTable($"{id}-table")
            {
                Fill = _ => true,
                Bind = Bind
            };

            table.DataService<TTable>(descriptor => descriptor.WithDomain(domain));

            var list = new ListDetailControl()
            {
                ServiceFactory = renderContext => DataServiceDescriptor.QueryData(CoreHub.GetUri<TList>()?.BindParameters(renderContext.Request)?.ToString()),
                Bind = Bind
            };
            var view = new ControlView(id)
            {
                Layout = _ => TypeLayoutView.ToggleGroup
            };

            view.Add(new ControlViewHeader($"{id}-header").Add(search));
            view.Add
            (
                new ControlViewItem($"{id}-view-table")
                {
                    Icon = _ => new IconTable(),
                    Title = _ => "kleenestar.core:view.table.title"
                }.Add(table),
                new ControlViewItem($"{id}-view-list")
                {
                    Icon = _ => new IconList(),
                    Title = _ => "kleenestar.core:view.list.title"
                }.Add(list)
            );
            view.Add(new ControlViewFooter($"{id}-footer").Add(new ControlPagination(pagingId)));

            return view;
        }
    }
}
