using KleeneStar.Core.WebApproval;
using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebQuickfilter;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Core.WebWorkflow;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebIndex.Queries;
using WebExpress.WebUI.WebControl;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.Test.WebManager
{
    /// <summary>
    /// Tests multi-step approvals: steps are passed in order and decided by their approvers -
    /// one, all, or a quorum, accounts or group members; one rejection ends the approval and
    /// needs a reason; the requester does not decide; a step whose condition does not hold is
    /// passed over; every decision is kept; the outcome moves the object through its workflow,
    /// and reaching the request state asks for the approval.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestApprovalManager
    {
        private static readonly Guid WorkspaceId = Guid.Parse("C0C0C000-0000-4000-8000-000000000001");
        private static readonly Guid ClassId = Guid.Parse("C0C0C000-0000-4000-8000-000000000002");
        private static readonly Guid WorkflowId = Guid.Parse("C0C0C000-0000-4000-8000-000000000003");
        private static readonly Guid FieldId = Guid.Parse("C0C0C000-0000-4000-8000-000000000004");
        private static readonly Guid CategoryId = Guid.Parse("C0C0C000-0000-4000-8000-000000000005");
        private static readonly Guid DraftId = Guid.Parse("C0C0C000-0000-4000-8000-000000000006");
        private static readonly Guid AwaitingId = Guid.Parse("C0C0C000-0000-4000-8000-000000000007");
        private static readonly Guid ApprovedId = Guid.Parse("C0C0C000-0000-4000-8000-000000000008");
        private static readonly Guid RejectedId = Guid.Parse("C0C0C000-0000-4000-8000-000000000009");
        private static readonly Guid RequesterId = Guid.Parse("C0C0C000-0000-4000-8000-000000000011");
        private static readonly Guid ManagerId = Guid.Parse("C0C0C000-0000-4000-8000-000000000012");
        private static readonly Guid BoardOneId = Guid.Parse("C0C0C000-0000-4000-8000-000000000013");
        private static readonly Guid BoardTwoId = Guid.Parse("C0C0C000-0000-4000-8000-000000000014");
        private static readonly Guid OutsiderId = Guid.Parse("C0C0C000-0000-4000-8000-000000000015");
        private static readonly Guid CabId = Guid.Parse("C0C0C000-0000-4000-8000-000000000016");

        /// <summary>
        /// Seeds a change class with the workflow Draft → Awaiting approval → Approved | Rejected,
        /// five accounts and the group CAB with two of them.
        /// </summary>
        /// <param name="database">The per-test in-memory database name.</param>
        private static void Seed(string database)
        {
            CoreHubFixture.Initialize(database);

            using var db = CoreHubFixture.CreateDbContext(database);

            if (db.Workspaces.Any(x => x.Id == WorkspaceId))
            {
                return;
            }

            db.Workspaces.Add(new Workspace { Id = WorkspaceId, Key = "CHG", Name = "Changes" });
            db.Classes.Add(new Class { Id = ClassId, Name = "Change", WorkspaceId = WorkspaceId });
            db.StatusCategories.Add(new StatusCategory { Id = CategoryId, Name = "ToDo", Color = "#888888", IsDefault = true });
            db.Statuses.AddRange
            (
                new Status { Id = DraftId, Name = "Draft", ClassId = ClassId, CategoryId = CategoryId, State = StatusState.Active },
                new Status { Id = AwaitingId, Name = "Awaiting approval", ClassId = ClassId, CategoryId = CategoryId, State = StatusState.Active },
                new Status { Id = ApprovedId, Name = "Approved", ClassId = ClassId, CategoryId = CategoryId, State = StatusState.Active },
                new Status { Id = RejectedId, Name = "Rejected", ClassId = ClassId, CategoryId = CategoryId, State = StatusState.Active }
            );
            db.Workflows.Add(new Workflow
            {
                Id = WorkflowId,
                Name = "Change lifecycle",
                ClassId = ClassId,
                State = WorkflowState.Active,
                WorkflowStatuses =
                [
                    new WorkflowStatus { StatusId = DraftId, IsStart = true },
                    new WorkflowStatus { StatusId = AwaitingId },
                    new WorkflowStatus { StatusId = ApprovedId, IsEnd = true },
                    new WorkflowStatus { StatusId = RejectedId, IsEnd = true }
                ]
            });
            db.Transitions.AddRange
            (
                new Transition { Name = "Submit", WorkflowId = WorkflowId, SourceId = DraftId, TargetId = AwaitingId, State = TransitionState.Active },
                new Transition { Name = "Approve", WorkflowId = WorkflowId, SourceId = AwaitingId, TargetId = ApprovedId, State = TransitionState.Active },
                new Transition { Name = "Reject", WorkflowId = WorkflowId, SourceId = AwaitingId, TargetId = RejectedId, State = TransitionState.Active }
            );
            db.Fields.Add(new Field { Id = FieldId, Name = "Status", ClassId = ClassId, FieldType = FieldType.Workflow, WorkflowId = WorkflowId, State = FieldState.Active });

            Identity Account(Guid id, string name) => new() { Id = id, Name = name, UserName = name, Email = $"{name}@example.com", PasswordHash = "x" };

            var requester = Account(RequesterId, "requester");
            var manager = Account(ManagerId, "manager");
            var boardOne = Account(BoardOneId, "board.one");
            var boardTwo = Account(BoardTwoId, "board.two");
            var outsider = Account(OutsiderId, "outsider");
            var cab = new Group { Id = CabId, Name = "CAB" };

            db.Identities.AddRange(requester, manager, boardOne, boardTwo, outsider);
            db.Groups.Add(cab);
            db.Set<IdentityGroupMembership>().AddRange
            (
                new IdentityGroupMembership { Identity = boardOne, Group = cab },
                new IdentityGroupMembership { Identity = boardTwo, Group = cab }
            );
            db.SaveChanges();
        }

        /// <summary>
        /// Creates a change.
        /// </summary>
        /// <param name="database">The database.</param>
        /// <param name="summary">The summary.</param>
        /// <returns>The object id.</returns>
        private static Guid Change(string database, string summary)
        {
            var id = Guid.NewGuid();

            using var db = CoreHubFixture.CreateDbContext(database);

            db.Objects.Add(new ObjectEntity(id) { Key = "CHG-" + Random.Shared.Next(1000, 9999), Summary = summary, WorkspaceId = WorkspaceId, ClassId = ClassId });
            db.SaveChanges();

            return id;
        }

        /// <summary>
        /// Adds a policy.
        /// </summary>
        /// <param name="steps">The steps.</param>
        /// <param name="configure">Changes the policy before it is added.</param>
        /// <returns>The policy.</returns>
        private static ApprovalPolicy Policy(string steps, Action<ApprovalPolicy> configure = null)
        {
            var policy = new ApprovalPolicy
            {
                Name = "policy " + Guid.NewGuid().ToString("N")[..6],
                WorkspaceId = WorkspaceId,
                ClassId = ClassId,
                Steps = steps,
                State = ApprovalPolicyState.Active
            };

            configure?.Invoke(policy);
            CoreHub.ApprovalManager.AddPolicy(policy);

            return policy;
        }

        /// <summary>
        /// Returns the state an object's workflow field holds.
        /// </summary>
        /// <param name="objectId">The object.</param>
        /// <returns>The value.</returns>
        private static string StateOf(Guid objectId)
        {
            return CoreHub.ValueManager.GetValue(objectId, FieldId)?.Data;
        }

        /// <summary>
        /// A policy is refused with every problem: an unreadable line, an unknown approver, a
        /// broken condition, an unreachable quorum, a state of another workflow.
        /// </summary>
        [Fact]
        public void Validate_ReportsEveryProblem()
        {
            Seed(nameof(Validate_ReportsEveryProblem));

            var problems = CoreHub.ApprovalManager.Validate(new ApprovalPolicy
            {
                Name = "broken",
                WorkspaceId = WorkspaceId,
                ClassId = ClassId,
                RequestStatusId = Guid.NewGuid(),
                Steps = "no colon here\nBoard: 3 of manager, requester\nManager: any nobody.known\nLegal: any manager if Summary ~~"
            });

            Assert.Contains(problems, x => x.StartsWith("Line 1:", StringComparison.Ordinal));
            Assert.Contains(problems, x => x.StartsWith("Line 2:", StringComparison.Ordinal) && x.Contains("3 approvals", StringComparison.Ordinal));
            Assert.Contains(problems, x => x.StartsWith("Line 3:", StringComparison.Ordinal) && x.Contains("nobody.known", StringComparison.Ordinal));
            Assert.Contains(problems, x => x.StartsWith("Line 4:", StringComparison.Ordinal) && x.Contains("WQL", StringComparison.Ordinal));
            Assert.Contains(problems, x => x.Contains("request state", StringComparison.Ordinal));

            Assert.Empty(CoreHub.ApprovalManager.Validate(new ApprovalPolicy { Name = "cab", WorkspaceId = WorkspaceId, ClassId = ClassId, Steps = "Board: 2 of group:CAB within 48h" }));
        }

        /// <summary>
        /// The steps are passed in order: the board decides only after the manager, needs two of
        /// its members, and the approval ends approved with every decision kept.
        /// </summary>
        [Fact]
        public void Steps_ArePassedInOrder()
        {
            var database = nameof(Steps_ArePassedInOrder);
            Seed(database);

            var objectId = Change(database, "Upgrade the database");
            var policy = Policy("Manager: any manager\nBoard: 2 of group:CAB within 72h");
            var approval = CoreHub.ApprovalManager.Request(objectId, policy.Id, RequesterId, "please");

            Assert.Equal(ApprovalState.Pending, approval.State);
            Assert.True(CoreHub.ApprovalManager.IsApprover(approval, ManagerId));
            Assert.False(CoreHub.ApprovalManager.IsApprover(approval, BoardOneId));
            Assert.Throws<ApprovalRefusedException>(() => CoreHub.ApprovalManager.Decide(approval.Id, BoardOneId, ApprovalVerdict.Approve, null));

            var shown = approval.Version;

            approval = CoreHub.ApprovalManager.Decide(approval.Id, ManagerId, ApprovalVerdict.Approve, "fine by me", shown);
            Assert.Equal(1, approval.CurrentStep);

            // a decision made on the former step does not count for the one that waits by now
            Assert.Contains("changed meanwhile", Assert.Throws<ApprovalRefusedException>(() => CoreHub.ApprovalManager.Decide(approval.Id, BoardOneId, ApprovalVerdict.Approve, null, shown)).Message);
            Assert.True(CoreHub.ApprovalManager.IsApprover(approval, BoardOneId));
            Assert.False(CoreHub.ApprovalManager.IsApprover(approval, OutsiderId));

            approval = CoreHub.ApprovalManager.Decide(approval.Id, BoardOneId, ApprovalVerdict.Approve, null);
            Assert.Equal(ApprovalState.Pending, approval.State);

            // one vote per approver and step
            Assert.Throws<ApprovalRefusedException>(() => CoreHub.ApprovalManager.Decide(approval.Id, BoardOneId, ApprovalVerdict.Approve, null));

            approval = CoreHub.ApprovalManager.Decide(approval.Id, BoardTwoId, ApprovalVerdict.Approve, null);
            Assert.Equal(ApprovalState.Approved, approval.State);
            Assert.NotNull(approval.Completed);
            Assert.Equal(3, approval.Decisions.Count);
            Assert.Contains(approval.Decisions, x => x.IdentityId == ManagerId && x.Reason == "fine by me" && x.Step == 0);
            Assert.True(CoreHub.ApprovalManager.IsGranted(objectId));
        }

        /// <summary>
        /// An approval is not decided while the workspace of its object is archived.
        /// </summary>
        [Fact]
        public void Decide_InAnArchivedWorkspace_IsRefused()
        {
            var database = nameof(Decide_InAnArchivedWorkspace_IsRefused);
            Seed(database);

            var policy = Policy("Manager: any manager");
            var approval = CoreHub.ApprovalManager.Request(Change(database, "Upgrade the database"), policy.Id, RequesterId, null);

            SetState(WorkspaceState.Archived);

            Assert.False(CoreHub.ApprovalManager.IsApprover(approval, ManagerId));
            Assert.Throws<ApprovalRefusedException>(() => CoreHub.ApprovalManager.Decide(approval.Id, ManagerId, ApprovalVerdict.Approve, null));
            Assert.Equal(ApprovalState.Pending, CoreHub.ApprovalManager.GetApproval(approval.Id).State);

            SetState(WorkspaceState.Active);

            Assert.Equal(ApprovalState.Approved, CoreHub.ApprovalManager.Decide(approval.Id, ManagerId, ApprovalVerdict.Approve, null).State);

            static void SetState(WorkspaceState state)
            {
                var workspace = CoreHub.WorkspaceManager.GetWorkspace(WorkspaceId);

                workspace.State = state;
                CoreHub.WorkspaceManager.Update(workspace);
            }
        }

        /// <summary>
        /// A rejection needs a reason and ends the approval at once.
        /// </summary>
        [Fact]
        public void Rejection_NeedsAReasonAndEnds()
        {
            var database = nameof(Rejection_NeedsAReasonAndEnds);
            Seed(database);

            var objectId = Change(database, "Risky change");
            var policy = Policy("Board: all group:CAB, manager");
            var approval = CoreHub.ApprovalManager.Request(objectId, policy.Id, RequesterId, null);

            Assert.Throws<ApprovalRefusedException>(() => CoreHub.ApprovalManager.Decide(approval.Id, ManagerId, ApprovalVerdict.Reject, " "));

            approval = CoreHub.ApprovalManager.Decide(approval.Id, ManagerId, ApprovalVerdict.Reject, "No rollback plan.");

            Assert.Equal(ApprovalState.Rejected, approval.State);
            Assert.False(CoreHub.ApprovalManager.IsGranted(objectId));
            Assert.Throws<ApprovalRefusedException>(() => CoreHub.ApprovalManager.Decide(approval.Id, BoardOneId, ApprovalVerdict.Approve, null));
        }

        /// <summary>
        /// "all" needs every named account and one member of every named group.
        /// </summary>
        [Fact]
        public void All_NeedsEveryAccountAndEveryGroup()
        {
            var database = nameof(All_NeedsEveryAccountAndEveryGroup);
            Seed(database);

            var objectId = Change(database, "Joint decision");
            var policy = Policy("Board: all group:CAB, manager");
            var approval = CoreHub.ApprovalManager.Request(objectId, policy.Id, RequesterId, null);

            approval = CoreHub.ApprovalManager.Decide(approval.Id, BoardOneId, ApprovalVerdict.Approve, null);
            Assert.Equal(ApprovalState.Pending, approval.State);

            approval = CoreHub.ApprovalManager.Decide(approval.Id, ManagerId, ApprovalVerdict.Approve, null);
            Assert.Equal(ApprovalState.Approved, approval.State);
        }

        /// <summary>
        /// The requester does not decide their own request, unless the policy allows it.
        /// </summary>
        [Fact]
        public void Requester_DoesNotDecideUnlessAllowed()
        {
            var database = nameof(Requester_DoesNotDecideUnlessAllowed);
            Seed(database);

            var strict = Policy("Manager: any manager");
            var approval = CoreHub.ApprovalManager.Request(Change(database, "own"), strict.Id, ManagerId, null);

            Assert.False(CoreHub.ApprovalManager.IsApprover(approval, ManagerId));

            var relaxed = Policy("Manager: any manager", x => x.AllowSelfApproval = true);
            var own = CoreHub.ApprovalManager.Request(Change(database, "own too"), relaxed.Id, ManagerId, null);

            Assert.Equal(ApprovalState.Approved, CoreHub.ApprovalManager.Decide(own.Id, ManagerId, ApprovalVerdict.Approve, null).State);
        }

        /// <summary>
        /// A step whose condition does not hold is passed over; with none left, the approval is
        /// approved when it is requested. A second request under the same policy is refused
        /// while one is pending.
        /// </summary>
        [Fact]
        public void Conditions_PassStepsOver()
        {
            var database = nameof(Conditions_PassStepsOver);
            Seed(database);

            var policy = Policy("Legal: any manager if Summary ~ \"contract\"\nBoard: any group:CAB if Summary ~ \"outage\"");

            var routine = CoreHub.ApprovalManager.Request(Change(database, "Routine patch"), policy.Id, RequesterId, null);
            Assert.Equal(ApprovalState.Approved, routine.State);

            var outageId = Change(database, "Planned outage");
            var outage = CoreHub.ApprovalManager.Request(outageId, policy.Id, RequesterId, null);
            Assert.Equal(1, outage.CurrentStep);
            Assert.False(CoreHub.ApprovalManager.StepsOf(outage)[0].Applies);
            Assert.Throws<ApprovalRefusedException>(() => CoreHub.ApprovalManager.Request(outageId, policy.Id, RequesterId, null));

            // only the requester or an administrator withdraws
            Assert.Throws<ApprovalRefusedException>(() => CoreHub.ApprovalManager.Cancel(outage.Id, OutsiderId, administrator: false));
            Assert.Equal(ApprovalState.Cancelled, CoreHub.ApprovalManager.Cancel(outage.Id, RequesterId, administrator: false).State);
        }

        /// <summary>
        /// Reaching the request state asks for the approval; the outcome moves the object to the
        /// approved or the rejected state; the validator lets a move pass only when approved.
        /// </summary>
        [Fact]
        public void Workflow_RequestsAndFollowsTheOutcome()
        {
            var database = nameof(Workflow_RequestsAndFollowsTheOutcome);
            Seed(database);
            CoreHub.ApprovalManager.Connect();

            var policy = Policy("Manager: any manager", x =>
            {
                x.RequestStatusId = AwaitingId;
                x.ApprovedStatusId = ApprovedId;
                x.RejectedStatusId = RejectedId;
            });

            var approvedId = Change(database, "Goes through");
            var validator = new ApprovalGrantedValidator();

            Assert.True(CoreHub.WorkflowManager.ExecuteTransition(approvedId, FieldId, DraftId, RequesterId).Succeeded);
            Assert.True(CoreHub.WorkflowManager.ExecuteTransition(approvedId, FieldId, AwaitingId, RequesterId).Succeeded);

            var approval = Assert.Single(CoreHub.ApprovalManager.GetApprovals(approvedId));
            Assert.Equal(policy.Id, approval.PolicyId);
            Assert.Equal(RequesterId, approval.RequestedById);
            Assert.False(validator.Evaluate(new WorkflowRuleContext { Object = CoreHub.ObjectManager.GetObject(approvedId) }));

            CoreHub.ApprovalManager.Decide(approval.Id, ManagerId, ApprovalVerdict.Approve, null);

            Assert.Contains(StateOf(approvedId), new[] { ApprovedId.ToString(), "Approved" });
            Assert.True(validator.Evaluate(new WorkflowRuleContext { Object = CoreHub.ObjectManager.GetObject(approvedId) }));
            Assert.Null(CoreHub.ApprovalManager.GetApproval(approval.Id).Outcome);

            var rejectedId = Change(database, "Does not");
            CoreHub.WorkflowManager.ExecuteTransition(rejectedId, FieldId, DraftId, RequesterId);
            CoreHub.WorkflowManager.ExecuteTransition(rejectedId, FieldId, AwaitingId, RequesterId);
            CoreHub.ApprovalManager.Decide(CoreHub.ApprovalManager.GetApprovals(rejectedId)[0].Id, ManagerId, ApprovalVerdict.Reject, "Too risky.");

            Assert.Contains(StateOf(rejectedId), new[] { RejectedId.ToString(), "Rejected" });
        }

        /// <summary>
        /// An object taken back from the state that waits for its approval withdraws it; whoever
        /// submits it next is the requester, and does not approve it.
        /// </summary>
        [Fact]
        public void Workflow_WithdrawsWhatIsTakenBack()
        {
            var database = nameof(Workflow_WithdrawsWhatIsTakenBack);
            Seed(database);

            using (var db = CoreHubFixture.CreateDbContext(database))
            {
                db.Transitions.Add(new Transition { Name = "Return", WorkflowId = WorkflowId, SourceId = AwaitingId, TargetId = DraftId, State = TransitionState.Active });
                db.SaveChanges();
            }

            CoreHub.ApprovalManager.Connect();
            Policy("Manager: any manager", x =>
            {
                x.RequestStatusId = AwaitingId;
                x.ApprovedStatusId = ApprovedId;
            });

            var changeId = Change(database, "Returned");

            CoreHub.WorkflowManager.ExecuteTransition(changeId, FieldId, DraftId, RequesterId);
            CoreHub.WorkflowManager.ExecuteTransition(changeId, FieldId, AwaitingId, RequesterId);
            Assert.True(CoreHub.WorkflowManager.ExecuteTransition(changeId, FieldId, DraftId, OutsiderId).Succeeded);

            var former = Assert.Single(CoreHub.ApprovalManager.GetApprovals(changeId));

            Assert.Equal(ApprovalState.Cancelled, former.State);
            Assert.Equal("Withdrawn: the object was moved to 'Draft'.", former.Outcome);

            CoreHub.WorkflowManager.ExecuteTransition(changeId, FieldId, AwaitingId, ManagerId);

            var approval = CoreHub.ApprovalManager.GetApprovals(changeId).Single(x => x.State == ApprovalState.Pending);

            Assert.Equal(ManagerId, approval.RequestedById);
            Assert.False(CoreHub.ApprovalManager.IsApprover(approval, ManagerId));
        }

        /// <summary>
        /// An object that starts in the state requesting the approval asks for it once, without
        /// a transition - as a request filed in the portal does.
        /// </summary>
        [Fact]
        public void Workflow_RequestsInTheEntryState()
        {
            var database = nameof(Workflow_RequestsInTheEntryState);
            Seed(database);
            CoreHub.ApprovalManager.Connect();
            Policy("Manager: any manager", x => x.RequestStatusId = DraftId);

            var @object = new ObjectEntity { Key = "CHG-1", Summary = "New", WorkspaceId = WorkspaceId, ClassId = ClassId, CreatorId = RequesterId };

            using (CoreHub.CommitManager.BeginCommit(@object.Id, CommitType.Created, RequesterId))
            {
                CoreHub.ObjectManager.Add(@object);
                WorkflowStart.Apply(@object);
            }

            var approval = Assert.Single(CoreHub.ApprovalManager.GetApprovals(@object.Id));

            Assert.Equal(RequesterId, approval.RequestedById);
            Assert.Equal(ApprovalState.Pending, approval.State);
        }

        /// <summary>
        /// A workspace derived from the seeded one, with a class derived from its class.
        /// </summary>
        /// <param name="WorkspaceId">The workspace.</param>
        /// <param name="ClassId">The class.</param>
        /// <param name="FieldId">The workflow field of the class.</param>
        /// <param name="States">The states of its workflow by name; it has no rejected state.</param>
        /// <param name="ObjectId">An object of the class.</param>
        private sealed record Derived(Guid WorkspaceId, Guid ClassId, Guid FieldId, IReadOnlyDictionary<string, Guid> States, Guid ObjectId);

        /// <summary>
        /// Seeds the changes and a workspace derived from theirs.
        /// </summary>
        /// <param name="database">The per-test in-memory database name.</param>
        /// <returns>The derived workspace.</returns>
        private static Derived SeedDerived(string database)
        {
            Seed(database);
            CoreHub.ApprovalManager.Connect();

            var states = new[] { "Draft", "Awaiting approval", "Approved" }.ToDictionary(x => x, _ => Guid.NewGuid());
            var derived = new Derived(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), states, Guid.NewGuid());
            var workflowId = Guid.NewGuid();

            using var db = CoreHubFixture.CreateDbContext(database);

            // a private workspace is no base
            db.Workspaces.Single(x => x.Id == WorkspaceId).AccessModifier = WorkspaceAccessModifier.Public;
            db.Workspaces.Add(new Workspace { Id = derived.WorkspaceId, Key = "SUB", Name = "Derived", InheritedId = WorkspaceId });
            db.Classes.Add(new Class { Id = derived.ClassId, Name = "Derived change", WorkspaceId = derived.WorkspaceId, InheritedId = ClassId });
            db.Statuses.AddRange(states.Select(x => new Status { Id = x.Value, Name = x.Key, ClassId = derived.ClassId, CategoryId = CategoryId, State = StatusState.Active }));
            db.Workflows.Add(new Workflow
            {
                Id = workflowId,
                Name = "Derived lifecycle",
                ClassId = derived.ClassId,
                State = WorkflowState.Active,
                WorkflowStatuses = [.. states.Select(x => new WorkflowStatus { StatusId = x.Value, IsStart = x.Key == "Draft", IsEnd = x.Key == "Approved" })]
            });
            db.Transitions.AddRange
            (
                new Transition { Name = "Submit", WorkflowId = workflowId, SourceId = states["Draft"], TargetId = states["Awaiting approval"], State = TransitionState.Active },
                new Transition { Name = "Approve", WorkflowId = workflowId, SourceId = states["Awaiting approval"], TargetId = states["Approved"], State = TransitionState.Active }
            );
            db.Fields.Add(new Field { Id = derived.FieldId, Name = "Status", ClassId = derived.ClassId, FieldType = FieldType.Workflow, WorkflowId = workflowId, State = FieldState.Active });
            db.Objects.Add(new ObjectEntity(derived.ObjectId) { Key = "SUB-1", Summary = "Inherited", WorkspaceId = derived.WorkspaceId, ClassId = derived.ClassId });
            db.SaveChanges();

            return derived;
        }

        /// <summary>
        /// Adds a policy the derived workspace inherits, with the states of the base workflow.
        /// </summary>
        /// <returns>The policy.</returns>
        private static ApprovalPolicy InheritedPolicy()
        {
            return Policy("Manager: any manager", x =>
            {
                x.AccessModifier = WorkspaceAccessModifier.Protected;
                x.RequestStatusId = AwaitingId;
                x.ApprovedStatusId = ApprovedId;
                x.RejectedStatusId = RejectedId;
            });
        }

        /// <summary>
        /// A policy reaches the objects of the classes derived from its own.
        /// </summary>
        [Fact]
        public void Policies_AreInheritedByDerivedWorkspaces()
        {
            // arrange
            var derived = SeedDerived(nameof(Policies_AreInheritedByDerivedWorkspaces));
            var policy = InheritedPolicy();

            // act
            var policies = CoreHub.ApprovalManager.GetPoliciesFor(CoreHub.ObjectManager.GetObject(derived.ObjectId));

            // validation
            Assert.Equal(policy.Id, Assert.Single(policies).Id);
        }

        /// <summary>
        /// A private policy stays in its workspace and cannot be requested in a derived one.
        /// </summary>
        [Fact]
        public void Policies_PrivateOnesAreNotInherited()
        {
            // arrange
            var derived = SeedDerived(nameof(Policies_PrivateOnesAreNotInherited));
            var secret = Policy("Manager: any manager");

            // act
            var policies = CoreHub.ApprovalManager.GetPoliciesFor(CoreHub.ObjectManager.GetObject(derived.ObjectId));

            // validation
            Assert.Empty(policies);
            Assert.Throws<ApprovalRefusedException>(() => CoreHub.ApprovalManager.Request(derived.ObjectId, secret.Id, RequesterId, null));
        }

        /// <summary>
        /// The workflow of the derived class requests the inherited policy and is moved by it, each
        /// state found by its name.
        /// </summary>
        [Fact]
        public void Policies_FindTheStatesOfTheDerivedWorkflow()
        {
            // arrange
            var derived = SeedDerived(nameof(Policies_FindTheStatesOfTheDerivedWorkflow));
            var policy = InheritedPolicy();

            // act
            CoreHub.WorkflowManager.ExecuteTransition(derived.ObjectId, derived.FieldId, derived.States["Draft"], RequesterId);
            CoreHub.WorkflowManager.ExecuteTransition(derived.ObjectId, derived.FieldId, derived.States["Awaiting approval"], RequesterId);

            var requested = Assert.Single(CoreHub.ApprovalManager.GetApprovals(derived.ObjectId));
            var approval = CoreHub.ApprovalManager.Decide(requested.Id, ManagerId, ApprovalVerdict.Approve, null);

            // validation
            Assert.Equal(policy.Id, requested.PolicyId);
            Assert.Null(approval.Outcome);
            Assert.Contains(CoreHub.ValueManager.GetValue(derived.ObjectId, derived.FieldId)?.Data, new[] { derived.States["Approved"].ToString(), "Approved" });
        }

        /// <summary>
        /// A decision stands when the derived workflow has no state for it, and says so.
        /// </summary>
        [Fact]
        public void Policies_KeepTheDecisionWithoutAMatchingState()
        {
            // arrange
            var derived = SeedDerived(nameof(Policies_KeepTheDecisionWithoutAMatchingState));
            var policy = InheritedPolicy();
            var requested = CoreHub.ApprovalManager.Request(derived.ObjectId, policy.Id, RequesterId, null);

            // act
            var refused = CoreHub.ApprovalManager.Decide(requested.Id, ManagerId, ApprovalVerdict.Reject, "No.");

            // validation
            Assert.Equal(ApprovalState.Rejected, refused.State);
            Assert.Equal("The workflow has no state 'Rejected'.", refused.Outcome);
        }

        /// <summary>
        /// A disabled policy of the same name in the derived workspace switches the inherited one off.
        /// </summary>
        [Fact]
        public void Policies_ADisabledOneReplacesTheInherited()
        {
            // arrange
            var derived = SeedDerived(nameof(Policies_ADisabledOneReplacesTheInherited));
            var policy = InheritedPolicy();

            // act
            CoreHub.ApprovalManager.AddPolicy(new ApprovalPolicy { Name = policy.Name, WorkspaceId = derived.WorkspaceId, ClassId = derived.ClassId, Steps = policy.Steps, State = ApprovalPolicyState.Disabled });

            // validation
            Assert.Equal(ApprovalPolicyState.Disabled, Assert.Single(CoreHub.ApprovalManager.GetPoliciesFor(CoreHub.ObjectManager.GetObject(derived.ObjectId))).State);
            Assert.Equal(2, CoreHub.ApprovalManager.GetReachingPolicies(derived.WorkspaceId).Count);
        }

        /// <summary>
        /// The templates are valid policies once their groups exist.
        /// </summary>
        [Fact]
        public void Templates_AreReadable()
        {
            Seed(nameof(Templates_AreReadable));

            foreach (var template in ApprovalTemplates.All)
            {
                Assert.NotEmpty(ApprovalSteps.Parse(template.Steps));
                Assert.All(ApprovalSteps.Validate(template.Steps), x => Assert.Contains("unknown approver 'group:", x, StringComparison.Ordinal));
            }
        }

        /// <summary>
        /// The step editor reads every part of a step and writes the same policy back; a comment
        /// and a line that does not read stay as text, in their place.
        /// </summary>
        [Fact]
        public void Blocks_KeepEveryLine()
        {
            // arrange
            Seed(nameof(Blocks_KeepEveryLine));

            var steps = "# who decides\nManager: any manager within 24h\nno colon here\nBoard: 2 of group:CAB, outsider if Summary ~ \"database\" within 72h\nAll: all board.one, board.two";

            // act
            var written = ApprovalBlocks.ToSteps(ApprovalBlocks.ToTree(steps));

            // validation
            Assert.Empty(written.Problems);
            Assert.Equal(steps, written.Text);
            Assert.Equal(string.Empty, ApprovalBlocks.ToSteps(ApprovalBlocks.ToTree(null)).Text);
        }

        /// <summary>
        /// The step editor offers every account with a picture and every group with an icon.
        /// </summary>
        [Fact]
        public void Blocks_OfferApproversWithPicture()
        {
            // arrange
            Seed(nameof(Blocks_OfferApproversWithPicture));

            var input = ApprovalBlocks.Configure(new ControlFormItemInputBlocks("flow"));

            // act
            var element = Assert.IsAssignableFrom<HtmlElement>(input.Render(new RenderControlFormContext(null, null, null, null), null));
            var types = JsonNode.Parse(element.GetUserAttribute("data-types")).AsArray();

            // validation
            foreach (var (key, mark) in new[] { (ApprovalBlocks.GroupApprover, "icon"), (ApprovalBlocks.AccountApprover, "image") })
            {
                var options = types.Single(x => (string)x["key"] == key)["fields"][0]["options"].AsArray();

                Assert.NotEmpty(options);
                Assert.All(options, x => Assert.False(string.IsNullOrEmpty((string)x[mark])));
            }

            // an account without a picture shows its initials, a data address that arrives unchanged
            var manager = CoreHub.IdentityManager.GetIdentity(ManagerId);
            var picture = types.Single(x => (string)x["key"] == ApprovalBlocks.AccountApprover)["fields"][0]["options"].AsArray().Single(x => (string)x["value"] == manager.UserName);

            Assert.Equal(InitialsAvatar.Resolve(manager.Avatar, manager.Id, manager.Name ?? manager.UserName), (string)picture["image"]);
            Assert.StartsWith("data:image/svg+xml", (string)picture["image"]);
        }

        /// <summary>
        /// The step editor of the wizard offers steps at the top and approvers within a step only.
        /// </summary>
        [Fact]
        public void Blocks_LimitTheirLanes()
        {
            // arrange
            Seed(nameof(Blocks_LimitTheirLanes));

            var input = ApprovalBlocks.Configure(new ControlFormItemInputBlocks("flow"));

            // act
            var element = Assert.IsAssignableFrom<HtmlElement>(input.Render(new RenderControlFormContext(null, null, null, null), null));
            var step = JsonNode.Parse(element.GetUserAttribute("data-types")).AsArray().Single(x => (string)x["key"] == ApprovalBlocks.Step);

            // validation
            Assert.Equal("[\"step\",\"text\"]", element.GetUserAttribute("data-accepts"));
            Assert.Equal(["source", "group", "account"], step["branches"][0]["accepts"].AsArray().Select(x => (string)x));
            Assert.Equal(["group", "account"], step["branches"][1]["accepts"].AsArray().Select(x => (string)x));
        }

        /// <summary>
        /// The switch of the wizard is read as the boolean it sends and as the text of a posted form.
        /// </summary>
        /// <param name="body">The body of the request.</param>
        /// <param name="expected">The flag.</param>
        [Theory]
        [InlineData("{\"name\":\"CAB\",\"allowSelfApproval\":true}", true)]
        [InlineData("{\"name\":\"CAB\",\"allowSelfApproval\":false}", false)]
        [InlineData("{\"name\":\"CAB\",\"allowSelfApproval\":\"true\"}", true)]
        [InlineData("{\"name\":\"CAB\",\"allowSelfApproval\":\"on\"}", true)]
        [InlineData("{\"name\":\"CAB\",\"allowSelfApproval\":\"\"}", false)]
        [InlineData("{\"name\":\"CAB\"}", false)]
        public void Payload_ReadsTheSwitch(string body, bool expected)
        {
            // arrange
            var endpoint = typeof(global::KleeneStar.Core.WWW.Api._1_.ApprovalPolicies._workspacekey_.Index);
            var type = endpoint.GetNestedType("PolicyPayload", BindingFlags.NonPublic);

            // act
            var payload = JsonSerializer.Deserialize(body, type, JsonSerializerOptions.Web);
            var flag = type.GetProperty("AllowSelfApproval").GetValue(payload);

            // validation
            Assert.Equal(expected, endpoint.GetMethod("IsTrue", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, [flag]));
        }

        /// <summary>
        /// The filter of the pending approvals keeps the objects that await a decision, whoever
        /// has to decide, and lets go of them with the decision.
        /// </summary>
        [Fact]
        public void PendingFilter_FollowsTheDecision()
        {
            // arrange
            const string database = nameof(PendingFilter_FollowsTheDecision);
            Seed(database);

            var policy = Policy("Manager: any manager");
            var awaiting = Change(database, "awaits a decision");
            var plain = Change(database, "without an approval");

            List<Guid> Filtered()
            {
                using var db = CoreHubFixture.CreateDbContext(database);
                var query = new Query<ObjectEntity>().Where(x => x.WorkspaceId == WorkspaceId);

                return [.. ObjectKindQuickfilter.Apply(query, [ObjectKindQuickfilter.PendingApprovalId], null, null).Apply(db.Objects).Select(x => x.Id)];
            }

            // act and validation
            Assert.DoesNotContain(plain, Filtered());
            Assert.DoesNotContain(awaiting, Filtered());

            var approval = CoreHub.ApprovalManager.Request(awaiting, policy.Id, RequesterId, null);

            Assert.Equal([awaiting], Filtered());

            CoreHub.ApprovalManager.Decide(approval.Id, ManagerId, ApprovalVerdict.Approve, null);

            Assert.Empty(Filtered());
        }

        /// <summary>
        /// The WQL predicates find the objects by their approvals: pending ones, those awaiting the
        /// acting account, overdue ones and those whose latest approval ended in a state - of every
        /// policy or of one.
        /// </summary>
        [Fact]
        public void Wql_FindsObjectsByTheirApprovals()
        {
            // arrange
            const string database = nameof(Wql_FindsObjectsByTheirApprovals);
            Seed(database);

            var release = Policy("Manager: any manager within 1h", x => x.Name = "Übergabe");
            var board = Policy("CAB: any group:CAB");
            var overdue = Change(database, "overdue");
            var waiting = Change(database, "waits for the board");
            var approved = Change(database, "approved");
            var rejected = Change(database, "approved, then rejected");
            var cancelled = Change(database, "rejected, then withdrawn");
            var plain = Change(database, "without an approval");

            void Ask(Guid id, ApprovalPolicy policy, int age, ApprovalVerdict? verdict, bool cancel = false)
            {
                var approval = CoreHub.ApprovalManager.Request(id, policy.Id, RequesterId, null);

                if (verdict is { } decision)
                {
                    CoreHub.ApprovalManager.Decide(approval.Id, policy == board ? BoardOneId : ManagerId, decision, "reason");
                }
                else if (cancel)
                {
                    CoreHub.ApprovalManager.Cancel(approval.Id, RequesterId, false);
                }

                using var db = CoreHubFixture.CreateDbContext(database);
                var stored = db.Approvals.Single(x => x.Id == approval.Id);

                stored.Requested = stored.StepStarted = DateTime.UtcNow.AddHours(-age);
                db.SaveChanges();
            }

            Ask(overdue, release, 5, null);
            Ask(waiting, board, 5, null);
            Ask(approved, board, 5, ApprovalVerdict.Approve);
            Ask(rejected, board, 5, ApprovalVerdict.Approve);
            Ask(rejected, release, 4, ApprovalVerdict.Reject);
            Ask(cancelled, board, 5, ApprovalVerdict.Reject);
            Ask(cancelled, board, 4, null, true);

            void Holds(string wql, params Guid[] expected)
            {
                Assert.True(WqlFilter.TryValidate<ObjectEntity>(wql, out var error), $"{wql}: {error}");

                using var db = CoreHubFixture.CreateDbContext(database);

                Assert.Equal(expected.Order(), WqlFilter.Apply(wql, db.Objects.Where(x => x.WorkspaceId == WorkspaceId).ToList()).Select(x => x.Id).Order());
            }

            // act and validation
            Holds("approvalPending()", overdue, waiting);
            Holds("approvalPending(\"übergabe\")", overdue);
            Holds("approvalPending() and Summary ~ \"board\"", waiting);
            Holds("approvalPending(\"unknown\")");
            Holds("approvalOverdue()", overdue);
            Holds("approvalApproved()", approved);
            Holds($"approvalApproved(\"{board.Name}\")", approved, rejected);
            Holds("approvalRejected()", rejected, cancelled);
            Holds("approvalCancelled()", cancelled);
            Holds("not approvalPending() and not approvalApproved() and not approvalRejected()", plain);

            using (CoreHub.SessionManager.BeginIdentity(BoardOneId))
            {
                Holds("approvalAwaitingMe()", waiting);
            }

            using (CoreHub.SessionManager.BeginIdentity(OutsiderId))
            {
                Holds("approvalAwaitingMe()");
            }

            Holds("approvalAwaitingMe()");
            Assert.False(WqlFilter.TryValidate<ObjectEntity>("approvalPending(12)", out _));
            Assert.False(WqlFilter.TryValidate<ObjectEntity>("approvalPending(\"a\", \"b\")", out _));
        }

        /// <summary>
        /// The steps of every template pass the step editor unchanged, although the groups they
        /// name do not exist yet.
        /// </summary>
        [Fact]
        public void Blocks_KeepTheTemplates()
        {
            // arrange
            Seed(nameof(Blocks_KeepTheTemplates));

            // act and validation
            foreach (var template in ApprovalTemplates.All)
            {
                var written = ApprovalBlocks.ToSteps(ApprovalBlocks.ToTree(template.Steps));

                Assert.Empty(written.Problems);
                Assert.Equal
                (
                    ApprovalSteps.Parse(template.Steps).Select(x => (x.Name, x.Mode, x.Quorum, string.Join(",", x.Approvers), x.Condition, x.DueHours)),
                    ApprovalSteps.Parse(written.Text).Select(x => (x.Name, x.Mode, x.Quorum, string.Join(",", x.Approvers), x.Condition, x.DueHours))
                );
            }
        }

        /// <summary>
        /// What the editor cannot write is refused, naming the step.
        /// </summary>
        /// <param name="tree">The tree.</param>
        /// <param name="problem">The problem.</param>
        [Theory]
        [InlineData("{", "cannot be read")]
        [InlineData("""[{"type":"group","fields":{"name":"CAB"}}]""", "1: approvers belong into a step.")]
        [InlineData("""[{"type":"step","fields":{"name":"","mode":"any"},"branches":[{"key":"approvers","blocks":[{"type":"group","fields":{"name":"CAB"}}]}]}]""", "1: the step needs a name.")]
        [InlineData("""[{"type":"step","fields":{"name":"Board","mode":"any"},"branches":[]}]""", "1 Board: name the approvers.")]
        [InlineData("""[{"type":"step","fields":{"name":"Board","mode":"any"},"branches":[{"key":"approvers","blocks":[{"type":"account","fields":{"name":""}}]}]}]""", "1 Board: choose who approves.")]
        [InlineData("""[{"type":"step","fields":{"name":"Board"},"branches":[{"key":"approvers","blocks":[{"type":"group","fields":{"name":"CAB"}}]}]}]""", "1 Board: choose whether any, all or a number of approvers decide.")]
        [InlineData("""[{"type":"step","fields":{"name":"Board","mode":""},"branches":[{"key":"approvers","blocks":[{"type":"group","fields":{"name":"CAB"}}]}]}]""", "1 Board: choose whether any, all or a number of approvers decide.")]
        [InlineData("""[{"type":"step","fields":{"name":"Board","mode":"al"},"branches":[{"key":"approvers","blocks":[{"type":"group","fields":{"name":"CAB"}}]}]}]""", "1 Board: choose whether any, all or a number of approvers decide.")]
        [InlineData("""[{"type":"step","fields":{"name":"Board","mode":"quorum","quorum":"0"},"branches":[{"key":"approvers","blocks":[{"type":"group","fields":{"name":"CAB"}}]}]}]""", "1 Board: say how many have to approve.")]
        [InlineData("""[{"type":"step","fields":{"name":"Board","mode":"any","hours":"soon"},"branches":[{"key":"approvers","blocks":[{"type":"group","fields":{"name":"CAB"}}]}]}]""", "1 Board: a step needs at least an hour.")]
        [InlineData("""[{"type":"step","fields":{"name":"Board","mode":"any"},"branches":[{"key":"approvers","blocks":[{"type":"step","fields":{"name":"Inner"}}]}]}]""", "1 Board: a step holds approvers only.")]
        public void Blocks_NameTheStepOfAProblem(string tree, string problem)
        {
            // arrange
            Seed(nameof(Blocks_NameTheStepOfAProblem));

            // act
            var written = ApprovalBlocks.ToSteps(tree);

            // validation
            Assert.Contains(written.Problems, x => x.Contains(problem, StringComparison.Ordinal));
        }

        /// <summary>
        /// A problem of the written text names the step it came from instead of its line.
        /// </summary>
        [Fact]
        public void Blocks_ExplainTheProblemsOfTheText()
        {
            // arrange
            Seed(nameof(Blocks_ExplainTheProblemsOfTheText));

            // act
            var written = ApprovalBlocks.ToSteps(ApprovalBlocks.ToTree("Manager: any manager\nBoard: any group:Nobody"));

            // validation
            Assert.Empty(written.Problems);
            Assert.StartsWith("2 Board: ", Assert.Single(written.Explain(ApprovalSteps.Validate(written.Text))));
        }

        /// <summary>
        /// Every problem the checks report is told through a key, and each key has its sentence
        /// in both languages.
        /// </summary>
        [Fact]
        public void Problems_AreToldInTheReadersLanguage()
        {
            // arrange
            Seed(nameof(Problems_AreToldInTheReadersLanguage));

            // act
            var problems = CoreHub.ApprovalManager.Validate(null)
                .Concat(CoreHub.ApprovalManager.Validate(new ApprovalPolicy { WorkspaceId = WorkspaceId, ClassId = Guid.NewGuid() }))
                .Concat(CoreHub.ApprovalManager.Validate(new ApprovalPolicy
                {
                    Name = "broken",
                    WorkspaceId = WorkspaceId,
                    ClassId = ClassId,
                    RequestStatusId = AwaitingId,
                    ApprovedStatusId = AwaitingId,
                    RejectedStatusId = Guid.NewGuid(),
                    Steps = "no colon here\nBoard: 3 of manager, requester\nManager: any nobody.known\nLegal: any manager if Summary ~~\nNone: 0 of manager\nLate: any manager within 0h"
                }))
                .ToList();

            // validation
            foreach (var problem in problems)
            {
                Assert.Contains("kleenestar.core:approval.problem.", ApprovalProblemText.Translate(problem, key => key.EndsWith(".line", StringComparison.Ordinal) ? "{1}" : key));
            }

            foreach (var language in new[] { "de", "en" })
            {
                using var stream = typeof(ApprovalProblemText).Assembly.GetManifestResourceNames()
                    .Where(x => x.EndsWith($"Internationalization.{language}", StringComparison.OrdinalIgnoreCase))
                    .Select(typeof(ApprovalProblemText).Assembly.GetManifestResourceStream)
                    .Single();
                using var reader = new StreamReader(stream);
                var texts = reader.ReadToEnd().Split('\n');

                Assert.All(ApprovalProblemText.Keys.Select(x => x.Split(':')[1]), key => Assert.Contains(texts, x => x.StartsWith($"{key}=", StringComparison.Ordinal)));
            }
        }
    }
}
