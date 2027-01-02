using KleeneStar.Core.WebApproval;
using KleeneStar.Core.WebParameter;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using System.Threading;
using WebExpress.WebCore;
using WebExpress.WebCore.WebComponent;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// Multi-step approvals.
    /// </summary>
    /// <remarks>
    /// <para>
    /// An approval passes the steps of its policy in order; a step whose condition did not hold
    /// when the approval was requested is passed over. A step is decided when enough of its
    /// approvers agreed (<see cref="ApprovalMode"/>); one rejection ends the approval. Every
    /// decision is stored with its approver, time and reason, at most one per approver and
    /// step, and two approvers deciding at once cannot both complete a step - the approval's
    /// version token makes the later one decide again on the new state.
    /// </para>
    /// <para>
    /// Separation of duties: unless the policy allows it, neither the requester nor the applicant
    /// - whoever created the object - decides. The
    /// approvers of a step learn of it through their notification center; the outcome moves the
    /// object to the policy's approved or rejected state, as the last decider. Rules react to
    /// <c>approval.requested</c>, <c>approval.completed</c> and <c>approval.overdue</c>.
    /// </para>
    /// <para>
    /// An approval is given for what the object said. When a field the policy names as decisive
    /// changes afterwards, the approval is requested again: one nobody decided yet is judged
    /// anew in place, one with decisions is withdrawn, a granted one no longer counts
    /// (<see cref="IsGranted"/> asks for the latest). The former approval stays on record.
    /// </para>
    /// </remarks>
    public sealed class ApprovalManager : IApprovalManager
    {
        private readonly IComponentHub _componentHub;
        private readonly IHttpServerContext _httpServerContext;
        private readonly AsyncLocal<string> _repeating = new();
        private bool _connected;

        /// <inheritdoc/>
        public event EventHandler<ApprovalPolicy> PolicyAdded;

        /// <inheritdoc/>
        public event EventHandler<ApprovalPolicy> PolicyUpdated;

        /// <inheritdoc/>
        public event EventHandler<ApprovalPolicy> PolicyRemoved;

        /// <inheritdoc/>
        public event EventHandler<Approval> ApprovalRequested;

        /// <inheritdoc/>
        public event EventHandler<ApprovalDecision> ApprovalDecided;

        /// <inheritdoc/>
        public event EventHandler<Approval> ApprovalCompleted;

        /// <summary>
        /// An event that fires when an approval is requested, ends, or a step runs past its
        /// deadline - for whoever reacts to approvals (the automation plugin).
        /// </summary>
        public event EventHandler<ApprovalOccurrence> ApprovalOccurred;

        /// <summary>
        /// Initializes a new instance of the manager. Invoked by WebExpress via reflection.
        /// </summary>
        /// <param name="componentHub">The component hub.</param>
        /// <param name="httpServerContext">The HTTP server context.</param>
        [SuppressMessage("CodeQuality", "IDE0051:Remove unused private members", Justification = "Used via reflection.")]
        private ApprovalManager(IComponentHub componentHub, IHttpServerContext httpServerContext)
        {
            _componentHub = componentHub;
            _httpServerContext = httpServerContext;
        }

        /// <inheritdoc/>
        public IReadOnlyList<ApprovalPolicy> GetPolicies(Guid? workspaceId)
        {
            return ModelHub.GetApprovalPolicies(workspaceId);
        }

        /// <inheritdoc/>
        public ApprovalPolicy GetPolicy(Guid policyId)
        {
            return ModelHub.GetApprovalPolicy(policyId);
        }

        /// <summary>
        /// Returns the policies that reach a workspace: its own and the inherited ones their
        /// access modifiers let through.
        /// </summary>
        /// <param name="workspaceId">The workspace.</param>
        /// <returns>The policies, the workspace's own first.</returns>
        public IReadOnlyList<ApprovalPolicy> GetReachingPolicies(Guid workspaceId)
        {
            return ApprovalInheritance.Reaching(CoreHub.WorkspaceManager.GetWorkspace(workspaceId));
        }

        /// <summary>
        /// Returns the policies that apply to an object: those of its class and the inherited ones
        /// of the classes it derives from. A policy replaces the inherited one of the same name.
        /// Disabled policies are part of the answer.
        /// </summary>
        /// <param name="object">The object.</param>
        /// <returns>The policies.</returns>
        public IReadOnlyList<ApprovalPolicy> GetPoliciesFor(ObjectEntity @object)
        {
            return @object is null ? [] : ApprovalInheritance.For(CoreHub.WorkspaceManager.GetWorkspace(@object.WorkspaceId), @object.ClassId);
        }

        /// <inheritdoc/>
        public IReadOnlyList<string> Validate(ApprovalPolicy policy)
        {
            var problems = new List<string>();

            if (policy is null)
            {
                problems.Add("The policy is missing.");
                return problems;
            }

            if (string.IsNullOrWhiteSpace(policy.Name))
            {
                problems.Add("The policy needs a name.");
            }
            else if (ModelHub.GetApprovalPolicies(policy.WorkspaceId).Any(x => x.Id != policy.Id && string.Equals(x.Name, policy.Name.Trim(), StringComparison.OrdinalIgnoreCase)))
            {
                problems.Add($"The workspace already has a policy named '{policy.Name}'.");
            }

            var @class = CoreHub.ClassManager.GetClass(policy.ClassId);

            if (@class is null || @class.WorkspaceId != policy.WorkspaceId)
            {
                problems.Add("The policy needs a class of its workspace.");
            }
            else
            {
                var statuses = CoreHub.StatusManager.GetStatuses(new ClassIdParameter(@class.Id)).Select(x => x.Id).ToHashSet();

                foreach (var (state, label) in new[] { (policy.RequestStatusId, "request"), (policy.ApprovedStatusId, "approved"), (policy.RejectedStatusId, "rejected") })
                {
                    if (state is Guid id && !statuses.Contains(id))
                    {
                        problems.Add($"The {label} state does not belong to the class's workflow.");
                    }
                }

                // reaching the request state again on approval or rejection would request anew
                if (policy.RequestStatusId is not null && (policy.RequestStatusId == policy.ApprovedStatusId || policy.RequestStatusId == policy.RejectedStatusId))
                {
                    problems.Add("The request state cannot be the state an approval ends in.");
                }

                // the state changes with the approval itself, so it is never decisive
                if (policy.DecisiveFieldIds is { Count: > 0 } decisive
                    && decisive.Except(ClassFields.Active(@class.Id).Where(x => x.FieldType != FieldType.Workflow).Select(x => x.Id)).Any())
                {
                    problems.Add("A decisive field does not belong to the class.");
                }
            }

            problems.AddRange(ApprovalSteps.Validate(policy.Steps, @class?.Id));

            return problems;
        }

        /// <inheritdoc/>
        public IApprovalManager AddPolicy(ApprovalPolicy policy)
        {
            Require(policy);

            policy.Id = policy.Id == Guid.Empty ? Guid.NewGuid() : policy.Id;
            policy.Name = policy.Name.Trim();
            policy.Created = policy.Created == default ? DateTime.UtcNow : policy.Created;
            policy.Updated = DateTime.UtcNow;

            ModelHub.AddApprovalPolicy(policy);
            PolicyAdded?.Invoke(this, policy);

            return this;
        }

        /// <inheritdoc/>
        public IApprovalManager UpdatePolicy(ApprovalPolicy policy)
        {
            Require(policy);

            policy.Name = policy.Name.Trim();
            policy.Updated = DateTime.UtcNow;

            ModelHub.UpdateApprovalPolicy(policy);
            PolicyUpdated?.Invoke(this, policy);

            return this;
        }

        /// <inheritdoc/>
        public IApprovalManager RemovePolicy(Guid policyId)
        {
            var policy = ModelHub.GetApprovalPolicy(policyId);

            if (policy is null)
            {
                return this;
            }

            ModelHub.RemoveApprovalPolicy(policyId);
            PolicyRemoved?.Invoke(this, policy);

            return this;
        }

        /// <inheritdoc/>
        public IReadOnlyList<Approval> GetApprovals(Guid objectId)
        {
            return ModelHub.GetApprovals(objectId);
        }

        /// <summary>
        /// Returns the objects whose approvals meet a condition, for a filter that narrows what the
        /// caller may read by them.
        /// </summary>
        /// <param name="condition">The condition; <see cref="ApprovalCondition.Awaiting"/> asks for the acting account.</param>
        /// <param name="policy">The name of the policy the approvals follow, ignoring case, or
        /// <see langword="null"/> for every policy.</param>
        /// <returns>The ids of the objects.</returns>
        public IReadOnlySet<Guid> GetObjectIds(ApprovalCondition condition, string policy = null)
        {
            switch (condition)
            {
                case ApprovalCondition.Pending:
                    return ModelHub.GetApprovalObjectIds(ApprovalState.Pending, policy);
                case ApprovalCondition.Approved:
                    return ModelHub.GetApprovalObjectIds(ApprovalState.Approved, policy);
                case ApprovalCondition.Rejected:
                    return ModelHub.GetApprovalObjectIds(ApprovalState.Rejected, policy);
                case ApprovalCondition.Cancelled:
                    return ModelHub.GetApprovalObjectIds(ApprovalState.Cancelled, policy);
            }

            // who decides and how long a step may take is kept in the frozen steps
            var callerId = condition == ApprovalCondition.Awaiting ? CoreHub.SessionManager.GetCurrentIdentityId(null) : Guid.Empty;

            if (condition == ApprovalCondition.Awaiting && callerId == Guid.Empty)
            {
                return new HashSet<Guid>();
            }

            return ModelHub.GetApprovals(ApprovalState.Pending, int.MaxValue)
                .Where(x => policy is null || string.Equals(x.PolicyName, policy, StringComparison.OrdinalIgnoreCase))
                .Where(x => condition == ApprovalCondition.Awaiting ? IsApprover(x, callerId) : ApprovalView.IsOverdue(x))
                .Select(x => x.ObjectId)
                .ToHashSet();
        }

        /// <inheritdoc/>
        public Approval GetApproval(Guid approvalId)
        {
            return ModelHub.GetApproval(approvalId);
        }

        /// <inheritdoc/>
        public IReadOnlyList<ApprovalStep> StepsOf(Approval approval)
        {
            return ApprovalSteps.Of(approval);
        }

        /// <inheritdoc/>
        public Approval Request(Guid objectId, Guid policyId, Guid requesterId, string note)
        {
            var policy = ModelHub.GetApprovalPolicy(policyId);

            if (policy is not { State: ApprovalPolicyState.Active })
            {
                throw new ApprovalRefusedException("The approval policy is not in use.");
            }

            ObjectEntity @object;

            using (CoreHub.SecurityLevelManager?.BeginUnrestricted())
            {
                @object = CoreHub.ObjectManager.GetObject(objectId);
            }

            if (!GetPoliciesFor(@object).Any(x => x.Id == policy.Id))
            {
                throw new ApprovalRefusedException("The policy does not approve objects of this class.");
            }

            if (ModelHub.GetApprovals(objectId).Any(x => x.PolicyId == policy.Id && x.State == ApprovalState.Pending))
            {
                throw new ApprovalRefusedException("An approval under this policy is already pending.");
            }

            var steps = ApprovalSteps.Resolve(policy.Steps, @object, requesterId, policy.AllowSelfApproval);
            var first = NextApplying(steps, 0);
            var now = DateTime.UtcNow;
            var approval = new Approval
            {
                Id = Guid.NewGuid(),
                ObjectId = objectId,
                PolicyId = policy.Id,
                PolicyName = policy.Name,
                Steps = ApprovalSteps.Serialize(steps),
                AllowSelfApproval = policy.AllowSelfApproval,
                State = first < steps.Count ? ApprovalState.Pending : ApprovalState.Approved,
                CurrentStep = first,
                RequestedById = requesterId,
                Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
                Requested = now,
                StepStarted = now,
                Completed = first < steps.Count ? null : now,
                Version = Guid.NewGuid()
            };

            ModelHub.AddApproval(approval);
            ApprovalRequested?.Invoke(this, approval);

            ApprovalOccurred?.Invoke(this, new ApprovalOccurrence(ApprovalOccurrenceKind.Requested, approval, requesterId));

            if (approval.State == ApprovalState.Pending)
            {
                NotifyApprovers(approval, steps[first], @object);
            }
            else
            {
                // no step applies to this object: there is nobody to ask, and nothing to wait for
                Conclude(approval, requesterId);
            }

            return ModelHub.GetApproval(approval.Id);
        }

        /// <summary>
        /// Records the decision of an approver on the step awaiting decisions.
        /// </summary>
        /// <param name="approvalId">The approval.</param>
        /// <param name="identityId">The approver.</param>
        /// <param name="verdict">The verdict.</param>
        /// <param name="reason">The reason; required for a rejection.</param>
        /// <param name="expected">
        /// The <see cref="Approval.Version"/> the decision is made on, or <see langword="null"/> to
        /// decide whatever step awaits decisions by now.
        /// </param>
        /// <param name="objectVersion">
        /// The revision of the object the decision is made on, compared in the transaction storing
        /// it, or <see langword="null"/> for any.
        /// </param>
        /// <returns>The approval after the decision.</returns>
        /// <exception cref="ApprovalRefusedException">The decision is not possible.</exception>
        /// <exception cref="ObjectVersionConflictException">The object was changed meanwhile.</exception>
        public Approval Decide(Guid approvalId, Guid identityId, ApprovalVerdict verdict, string reason, Guid? expected = null, int? objectVersion = null)
        {
            if (verdict == ApprovalVerdict.Reject && string.IsNullOrWhiteSpace(reason))
            {
                throw new ApprovalRefusedException("A rejection needs a reason.");
            }

            // a concurrent decision on the same approval makes the write fail; the decision is
            // then taken again on the state the other one left
            for (var attempt = 0; attempt < 5; attempt++)
            {
                var approval = ModelHub.GetApproval(approvalId)
                    ?? throw new ApprovalRefusedException("The approval does not exist.");

                if (approval.State != ApprovalState.Pending)
                {
                    throw new ApprovalRefusedException("The approval has already been decided.");
                }

                // the write below compares the version once more, so this holds until then
                if (expected is Guid version && approval.Version != version)
                {
                    throw new ApprovalRefusedException("The approval was changed meanwhile.");
                }

                if (!IsApprover(approval, identityId))
                {
                    throw new ApprovalRefusedException("You do not decide this step of the approval.", forbidden: true);
                }

                var steps = ApprovalSteps.Of(approval);
                var step = steps[approval.CurrentStep];
                var now = DateTime.UtcNow;
                var decision = new ApprovalDecision
                {
                    Id = Guid.NewGuid(),
                    ApprovalId = approval.Id,
                    Step = approval.CurrentStep,
                    IdentityId = identityId,
                    Verdict = verdict,
                    Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
                    Decided = now
                };
                var advanced = false;

                if (verdict == ApprovalVerdict.Reject)
                {
                    approval.State = ApprovalState.Rejected;
                    approval.Completed = now;
                }
                else if (IsComplete(step, approval.CurrentStep, [.. approval.Decisions, decision]))
                {
                    var next = NextApplying(steps, approval.CurrentStep + 1);

                    if (next >= steps.Count)
                    {
                        approval.State = ApprovalState.Approved;
                        approval.Completed = now;
                    }
                    else
                    {
                        approval.CurrentStep = next;
                        approval.StepStarted = now;
                        advanced = true;
                    }
                }

                if (!ModelHub.UpdateApproval(approval, decision, objectVersion))
                {
                    continue;
                }

                ApprovalDecided?.Invoke(this, decision);

                if (advanced)
                {
                    NotifyApprovers(approval, steps[approval.CurrentStep], ReadObject(approval.ObjectId));
                }

                if (approval.State != ApprovalState.Pending)
                {
                    Conclude(approval, identityId);
                }

                return ModelHub.GetApproval(approval.Id);
            }

            throw new ApprovalRefusedException("The approval is being decided by somebody else; try again.");
        }

        /// <inheritdoc/>
        public Approval Cancel(Guid approvalId, Guid identityId, bool administrator)
        {
            var approval = ModelHub.GetApproval(approvalId)
                ?? throw new ApprovalRefusedException("The approval does not exist.");

            if (approval.State != ApprovalState.Pending)
            {
                throw new ApprovalRefusedException("The approval has already been decided.");
            }

            if (!administrator && (identityId == Guid.Empty || identityId != approval.RequestedById))
            {
                throw new ApprovalRefusedException("Only the requester or an administrator withdraws an approval.", forbidden: true);
            }

            approval.State = ApprovalState.Cancelled;
            approval.Completed = DateTime.UtcNow;

            if (!ModelHub.UpdateApproval(approval, null))
            {
                throw new ApprovalRefusedException("The approval is being decided by somebody else; try again.");
            }

            Conclude(approval, identityId);

            return ModelHub.GetApproval(approval.Id);
        }

        /// <inheritdoc/>
        public bool IsApprover(Approval approval, Guid identityId)
        {
            if (approval is not { State: ApprovalState.Pending } || identityId == Guid.Empty)
            {
                return false;
            }

            if (!approval.AllowSelfApproval && identityId == approval.RequestedById)
            {
                return false;
            }

            var steps = ApprovalSteps.Of(approval);

            if (approval.CurrentStep < 0 || approval.CurrentStep >= steps.Count)
            {
                return false;
            }

            if (approval.Decisions.Any(x => x.Step == approval.CurrentStep && x.IdentityId == identityId))
            {
                return false;
            }

            var step = steps[approval.CurrentStep];

            if (!step.Identities.Contains(identityId) && !GroupsOf(identityId).Overlaps(step.Groups))
            {
                return false;
            }

            if (ReadObject(approval.ObjectId) is not { } @object)
            {
                return true;
            }

            // a rule may request the approval, so the applicant is told by the object
            if (!approval.AllowSelfApproval && identityId == ApprovalSteps.ApplicantOf(@object, approval.RequestedById))
            {
                return false;
            }

            // nobody decides about an object whose workspace is archived: it is read-only
            return !WorkspaceArchive.IsArchived(@object.WorkspaceId);
        }

        /// <inheritdoc/>
        public bool IsGranted(Guid objectId)
        {
            return ModelHub.IsApproved(objectId);
        }

        /// <inheritdoc/>
        public int RaiseOverdue(DateTime now)
        {
            var overdue = 0;

            foreach (var approval in ModelHub.GetApprovals(ApprovalState.Pending, 1000))
            {
                var steps = ApprovalSteps.Of(approval);

                if (approval.CurrentStep >= steps.Count || steps[approval.CurrentStep].DueHours is not int hours
                    || approval.StepStarted.AddHours(hours) > now)
                {
                    continue;
                }

                overdue++;

                // raised on every check that finds the step overdue; a listener keys it by
                // approval and step, so the next check adds nothing
                ApprovalOccurred?.Invoke(this, new ApprovalOccurrence(ApprovalOccurrenceKind.Overdue, approval, Guid.Empty, steps[approval.CurrentStep].Name));
            }

            return overdue;
        }

        /// <inheritdoc/>
        public void Connect()
        {
            if (_connected)
            {
                return;
            }

            _connected = true;

            CoreHub.WorkflowManager.TransitionExecuted += (_, result) => OnTransition(result);
            CoreHub.CommitManager.CommitAdded += (_, commit) => OnCommit(commit);
        }

        /// <summary>
        /// Requests the approvals again that were given for what the object no longer says.
        /// </summary>
        /// <param name="commit">What was written.</param>
        private void OnCommit(Commit commit)
        {
            if (commit is null || commit.Type == CommitType.Deleted)
            {
                return;
            }

            // a transition is judged when it has run
            if (commit.Type != CommitType.Transitioned)
            {
                OnEntry(commit);
            }

            if (commit.Type == CommitType.Created)
            {
                return;
            }

            var changed = (commit.Changes ?? [])
                .Where(x => x.FieldId is not null && !Same(x.FieldId.Value, x.OldValue, x.NewValue))
                .GroupBy(x => x.FieldId.Value)
                .ToDictionary(x => x.Key, x => x.First().Name);

            if (changed.Count == 0)
            {
                return;
            }

            // the latest approval under each policy is the one that counts
            var latest = ModelHub.GetApprovals(commit.ObjectId)
                .Where(x => x.State != ApprovalState.Cancelled)
                .GroupBy(x => x.PolicyId)
                .Select(x => x.First())
                .Where(x => x.State is ApprovalState.Pending or ApprovalState.Approved)
                .ToList();

            if (latest.Count == 0 || ReadObject(commit.ObjectId) is not { } @object)
            {
                return;
            }

            foreach (var approval in latest)
            {
                if (ModelHub.GetApprovalPolicy(approval.PolicyId) is not { State: ApprovalPolicyState.Active } policy)
                {
                    continue;
                }

                var names = DecisiveFields(policy, @object.ClassId)
                    .Where(changed.ContainsKey)
                    .Select(x => changed[x])
                    .ToList();

                if (names.Count == 0)
                {
                    continue;
                }

                try
                {
                    Repeat(approval, policy, string.Join(", ", names), commit.CreatedById ?? CoreHub.SessionManager.GetCurrentIdentityId(null));
                }
                catch (ApprovalRefusedException ex)
                {
                    _httpServerContext?.Log?.Warning($"The approval '{policy.Name}' of {commit.ObjectKey} was not requested again: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// Returns the fields an approval stands for: those the policy calls decisive, and those
        /// that say whose approver is determined.
        /// </summary>
        /// <param name="policy">The policy.</param>
        /// <param name="classId">The class of the object.</param>
        /// <returns>The fields.</returns>
        private static List<Guid> DecisiveFields(ApprovalPolicy policy, Guid classId)
        {
            var decisive = policy.DecisiveFieldIds ?? [];

            // a derived class may define a field of its own in place of the inherited one
            var placements = decisive.Count == 0 ? null : ClassFields.Placements(classId);

            return [.. decisive
                .Select(x => placements.GetValueOrDefault(x, x))
                .Concat(ApprovalSteps.FieldsOf(policy.Steps, classId).Select(x => x.Id))
                .Distinct()];
        }

        /// <summary>
        /// Requests the approvals of a state an object starts in: a new object reaches the entry
        /// state of its workflow without a transition.
        /// </summary>
        /// <param name="commit">What was written.</param>
        private void OnEntry(Commit commit)
        {
            foreach (var change in (commit.Changes ?? []).Where(x => x.FieldId is not null && string.IsNullOrWhiteSpace(x.OldValue) && !string.IsNullOrWhiteSpace(x.NewValue)))
            {
                if (CoreHub.FieldManager.GetField(change.FieldId.Value) is not { FieldType: FieldType.Workflow, WorkflowId: not null } field || ReadObject(commit.ObjectId) is not { } @object)
                {
                    continue;
                }

                var policies = GetPoliciesFor(@object).Where(x => x.State == ApprovalPolicyState.Active && x.RequestStatusId is not null).ToList();

                if (policies.Count == 0)
                {
                    continue;
                }

                var status = CoreHub.WorkflowManager.ResolveStatus(CoreHub.WorkflowManager.GetWorkflowWithStructure(field.WorkflowId.Value), change.NewValue);
                var requesterId = commit.CreatedById ?? @object.CreatorId ?? Guid.Empty;

                foreach (var policy in policies.Where(x => status is not null && ApprovalInheritance.StateIn(x.RequestStatusId, field.WorkflowId) == status.Id))
                {
                    try
                    {
                        Request(@object.Id, policy.Id, requesterId, null);
                    }
                    catch (ApprovalRefusedException)
                    {
                        // one is already pending
                    }
                }
            }
        }

        /// <summary>
        /// Requests an approval again after the object changed.
        /// </summary>
        /// <param name="approval">The approval that counted so far.</param>
        /// <param name="policy">Its policy.</param>
        /// <param name="fields">The names of the changed fields.</param>
        /// <param name="actorId">Who changed them, or <see cref="Guid.Empty"/>.</param>
        private void Repeat(Approval approval, ApprovalPolicy policy, string fields, Guid actorId)
        {
            var @object = ReadObject(approval.ObjectId);

            // a finished record is corrected, not ordered again
            if (@object is null || WorkspaceArchive.IsArchived(@object.WorkspaceId) || IsClosed(@object))
            {
                return;
            }

            if (approval.State == ApprovalState.Pending && approval.Decisions.Count == 0)
            {
                Reconsider(approval, policy, @object, actorId);

                return;
            }

            if (approval.State == ApprovalState.Pending)
            {
                approval.State = ApprovalState.Cancelled;
                approval.Completed = DateTime.UtcNow;
                approval.Outcome = $"Withdrawn: {fields} changed after the request.";

                if (!ModelHub.UpdateApproval(approval, null))
                {
                    // somebody decided at this very moment; what counts now is read again
                    if (ModelHub.GetApproval(approval.Id) is { State: ApprovalState.Pending or ApprovalState.Approved } current)
                    {
                        Repeat(current, policy, fields, actorId);
                    }

                    return;
                }

                Conclude(approval, actorId);
            }

            var requesterId = actorId != Guid.Empty ? actorId : approval.RequestedById;
            var former = _repeating.Value;

            _repeating.Value = $"Requested again: {fields} changed.";

            try
            {
                // back to the state that waits for the approval, where the workflow knows a way;
                // reaching it requests the approval
                if (policy.RequestStatusId is Guid statusId)
                {
                    Move(@object, statusId, actorId);
                }

                if (!ModelHub.GetApprovals(approval.ObjectId).Any(x => x.PolicyId == policy.Id && x.Id != approval.Id && x.Requested > approval.Requested && x.State != ApprovalState.Cancelled))
                {
                    Request(approval.ObjectId, policy.Id, requesterId, _repeating.Value);
                }
            }
            finally
            {
                _repeating.Value = former;
            }
        }

        /// <summary>
        /// Judges the steps of an approval nobody decided yet against what the object says now.
        /// </summary>
        /// <param name="approval">The pending approval.</param>
        /// <param name="policy">Its policy.</param>
        /// <param name="object">The object.</param>
        /// <param name="actorId">Who changed the object, or <see cref="Guid.Empty"/>.</param>
        private void Reconsider(Approval approval, ApprovalPolicy policy, ObjectEntity @object, Guid actorId)
        {
            var former = ApprovalSteps.Of(approval);
            var steps = ApprovalSteps.Resolve(policy.Steps, @object, approval.RequestedById, approval.AllowSelfApproval);
            var first = NextApplying(steps, 0);
            var written = ApprovalSteps.Serialize(steps);

            if (written == approval.Steps && first == approval.CurrentStep)
            {
                return;
            }

            var now = DateTime.UtcNow;

            approval.Steps = written;
            approval.CurrentStep = first;
            approval.StepStarted = now;

            if (first >= steps.Count)
            {
                approval.State = ApprovalState.Approved;
                approval.Completed = now;
            }

            // a decision at this very moment was made on the former steps; the next change of a
            // decisive field finds it
            if (!ModelHub.UpdateApproval(approval, null))
            {
                if (ModelHub.GetApproval(approval.Id) is { State: ApprovalState.Pending or ApprovalState.Approved, Decisions.Count: > 0 } decided)
                {
                    Repeat(decided, policy, string.Join(", ", DecisiveFields(policy, @object.ClassId).Select(x => CoreHub.FieldManager.GetField(x)?.Name).Where(x => x is not null)), actorId);
                }

                return;
            }

            if (approval.State != ApprovalState.Pending)
            {
                Conclude(approval, actorId);
            }
            else if (!Serves(former.ElementAtOrDefault(approval.CurrentStep), steps[first]))
            {
                NotifyApprovers(approval, steps[first], @object);
            }

            static bool Serves(ApprovalStep before, ApprovalStep after)
            {
                return before is not null && before.Applies && before.Identities.SequenceEqual(after.Identities) && before.Groups.SequenceEqual(after.Groups);
            }
        }

        /// <summary>
        /// Determines whether two stored values of a field say the same. Only a field of numbers
        /// is compared by number: in a text, 00123 and 123 are two things.
        /// </summary>
        /// <param name="fieldId">The field.</param>
        /// <param name="before">The former value.</param>
        /// <param name="after">The new value.</param>
        /// <returns><see langword="true"/> when nothing changed.</returns>
        private static bool Same(Guid fieldId, string before, string after)
        {
            // no thousands separator: 1,5 would be read as 15
            return string.Equals(before ?? string.Empty, after ?? string.Empty, StringComparison.Ordinal)
                || decimal.TryParse(before, NumberStyles.Float, CultureInfo.InvariantCulture, out var left)
                    && decimal.TryParse(after, NumberStyles.Float, CultureInfo.InvariantCulture, out var right)
                    && left == right
                    && CoreHub.FieldManager.GetField(fieldId)?.FieldType is FieldType.Number or FieldType.Rating or FieldType.Slider;
        }

        /// <summary>
        /// Determines whether an object is in a state that closes it.
        /// </summary>
        /// <param name="object">The object.</param>
        /// <returns><see langword="true"/> for a finished object.</returns>
        private static bool IsClosed(ObjectEntity @object)
        {
            var field = ClassFields.Active(@object.ClassId).FirstOrDefault(x => x.FieldType == FieldType.Workflow && x.WorkflowId is not null);

            return field is not null
                && CoreHub.WorkflowManager.GetWorkflowWithStructure(field.WorkflowId.Value) is { } workflow
                && ObjectRelationWorkflowRules.IsClosing(CoreHub.WorkflowManager.ResolveStatus(workflow, CoreHub.ValueManager.GetValue(@object.Id, field.Id)?.Data));
        }

        /// <summary>
        /// Requests the approvals whose request state the object just reached, and withdraws those
        /// whose request state it left undecided.
        /// </summary>
        /// <param name="result">The move.</param>
        private void OnTransition(WorkflowTransitionResult result)
        {
            if (result?.Outcome != WorkflowTransitionOutcome.Executed || result.Target is null)
            {
                return;
            }

            var @object = ReadObject(result.ObjectId);

            if (@object is null)
            {
                return;
            }

            var policies = GetPoliciesFor(@object).Where(x => x.State == ApprovalPolicyState.Active && x.RequestStatusId is not null).ToList();

            if (policies.Count == 0)
            {
                return;
            }

            var workflowId = CoreHub.FieldManager.GetField(result.FieldId)?.WorkflowId;
            var actorId = result.IdentityId != Guid.Empty ? result.IdentityId : CoreHub.SessionManager.GetCurrentIdentityId(null);

            foreach (var policy in policies.Where(x => result.Source is not null && result.Source.Id != result.Target.Id && ApprovalInheritance.StateIn(x.RequestStatusId, workflowId) == result.Source.Id))
            {
                // whoever moves on to the approved state still waits for the decision
                if (ApprovalInheritance.StateIn(policy.ApprovedStatusId, workflowId) != result.Target.Id)
                {
                    Withdraw(@object.Id, policy, result.Target.Name, actorId);
                }
            }

            foreach (var policy in policies.Where(x => ApprovalInheritance.StateIn(x.RequestStatusId, workflowId) == result.Target.Id))
            {
                try
                {
                    Request(@object.Id, policy.Id, actorId, _repeating.Value);
                }
                catch (ApprovalRefusedException)
                {
                    // one is already pending - reaching the state again does not ask twice
                }
            }
        }

        /// <summary>
        /// Withdraws the pending approval of an object that was taken out of the state that waits
        /// for it. Left open, it would be decided about something nobody asks for anymore, and
        /// whoever submits the object next would not count as its requester.
        /// </summary>
        /// <param name="objectId">The object.</param>
        /// <param name="policy">The policy.</param>
        /// <param name="target">The name of the state the object was moved to.</param>
        /// <param name="actorId">Who moved it, or <see cref="Guid.Empty"/>.</param>
        private void Withdraw(Guid objectId, ApprovalPolicy policy, string target, Guid actorId)
        {
            var approval = ModelHub.GetApprovals(objectId).FirstOrDefault(x => x.PolicyId == policy.Id && x.State == ApprovalState.Pending);

            if (approval is null)
            {
                return;
            }

            approval.State = ApprovalState.Cancelled;
            approval.Completed = DateTime.UtcNow;
            approval.Outcome = $"Withdrawn: the object was moved to '{target}'.";

            // a decision at this very moment stands
            if (ModelHub.UpdateApproval(approval, null))
            {
                Conclude(approval, actorId);
            }
        }

        /// <summary>
        /// Ends an approval: tells the requester, lets rules react, and moves the object to the
        /// state the policy names for the outcome.
        /// </summary>
        /// <param name="approval">The decided approval.</param>
        /// <param name="actorId">Who decided last, on whose behalf the object is moved.</param>
        private void Conclude(Approval approval, Guid actorId)
        {
            ApprovalCompleted?.Invoke(this, approval);

            var outcome = approval.State.ToString().ToLowerInvariant();

            ApprovalOccurred?.Invoke(this, new ApprovalOccurrence(ApprovalOccurrenceKind.Completed, approval, actorId));

            var @object = ReadObject(approval.ObjectId);

            if (@object is null)
            {
                return;
            }

            if (approval.RequestedById != Guid.Empty && approval.RequestedById != actorId)
            {
                Notify(approval.RequestedById, $"kleenestar.core:approval.notification.{outcome}", @object);
            }

            var policy = ModelHub.GetApprovalPolicy(approval.PolicyId);
            var target = approval.State switch
            {
                ApprovalState.Approved => policy?.ApprovedStatusId,
                ApprovalState.Rejected => policy?.RejectedStatusId,
                _ => null
            };

            if (target is not Guid statusId)
            {
                return;
            }

            var message = Move(@object, statusId, actorId);

            if (message is not null)
            {
                approval.Outcome = message;
                ModelHub.UpdateApproval(approval, null);
            }
        }

        /// <summary>
        /// Moves an object through its workflow.
        /// </summary>
        /// <param name="object">The object.</param>
        /// <param name="statusId">The target state.</param>
        /// <param name="actorId">On whose behalf.</param>
        /// <returns>Why the move did not happen, or <see langword="null"/> when it did.</returns>
        private static string Move(ObjectEntity @object, Guid statusId, Guid actorId)
        {
            var field = ClassFields.Active(@object.ClassId).FirstOrDefault(x => x.FieldType == FieldType.Workflow);

            if (field is null)
            {
                return "The class has no workflow field.";
            }

            // the state of an inherited policy belongs to the workflow of the base class
            if (ApprovalInheritance.StateIn(statusId, field.WorkflowId) is not Guid targetId)
            {
                return $"The workflow has no state '{CoreHub.StatusManager.GetStatus(statusId)?.Name}'.";
            }

            try
            {
                using var unrestricted = CoreHub.SecurityLevelManager?.BeginUnrestricted();

                var result = CoreHub.WorkflowManager.ExecuteTransition(@object.Id, field.Id, targetId, actorId);

                return result?.Outcome == WorkflowTransitionOutcome.Executed
                    ? null
                    : $"The move after the decision was refused: {result?.Outcome} {result?.Message}".Trim();
            }
            catch (Exception ex)
            {
                return $"The move after the decision failed: {ex.Message}";
            }
        }

        /// <summary>
        /// Tells the approvers of a step that it awaits them.
        /// </summary>
        /// <param name="approval">The approval.</param>
        /// <param name="step">The step.</param>
        /// <param name="object">The object.</param>
        private static void NotifyApprovers(Approval approval, ApprovalStep step, ObjectEntity @object)
        {
            var recipients = new HashSet<Guid>(step.Identities);

            foreach (var groupId in step.Groups)
            {
                foreach (var membership in CoreHub.GroupManager.GetGroup(groupId)?.GroupMemberships ?? [])
                {
                    if (membership.Identity?.Id is Guid memberId)
                    {
                        recipients.Add(memberId);
                    }
                }
            }

            if (!approval.AllowSelfApproval)
            {
                recipients.Remove(approval.RequestedById);
                recipients.Remove(ApprovalSteps.ApplicantOf(@object, approval.RequestedById));
            }

            foreach (var recipient in recipients)
            {
                Notify(recipient, step.Review ? "kleenestar.core:approval.notification.review" : "kleenestar.core:approval.notification.pending", @object);
            }
        }

        /// <summary>
        /// Puts a notification about an object into an account's notification center.
        /// </summary>
        /// <param name="identityId">The account.</param>
        /// <param name="messageKey">The i18n key of the message.</param>
        /// <param name="object">The object.</param>
        private static void Notify(Guid identityId, string messageKey, ObjectEntity @object)
        {
            var subject = NotificationSubject.Describe(@object);

            // the notification center addresses the identity acting on the call chain
            using var addressed = CoreHub.SessionManager.BeginIdentity(identityId);

            CoreHub.NotificationCenterManager?.Record("kleenestar.core:approval.notification.title", messageKey, subject?.Label, subject?.TargetUri, subject?.IconUri);
        }

        /// <summary>
        /// Determines whether a step has enough approvals.
        /// </summary>
        /// <param name="step">The step.</param>
        /// <param name="index">The step's index.</param>
        /// <param name="decisions">The decisions of the approval.</param>
        /// <returns><see langword="true"/> when the step is approved.</returns>
        private static bool IsComplete(ApprovalStep step, int index, IEnumerable<ApprovalDecision> decisions)
        {
            var approvers = decisions
                .Where(x => x.Step == index && x.Verdict == ApprovalVerdict.Approve)
                .Select(x => x.IdentityId)
                .Distinct()
                .ToList();

            return step.Mode switch
            {
                ApprovalMode.Any => approvers.Count >= 1,
                ApprovalMode.Quorum => approvers.Count >= Math.Max(1, step.Quorum),
                _ => step.Identities.All(approvers.Contains)
                    && step.Groups.All(group => approvers.Any(x => GroupsOf(x).Contains(group)))
            };
        }

        /// <summary>
        /// Returns the index of the next step that applies.
        /// </summary>
        /// <param name="steps">The steps.</param>
        /// <param name="from">The index to start at.</param>
        /// <returns>The index, or the number of steps when none is left.</returns>
        private static int NextApplying(IReadOnlyList<ApprovalStep> steps, int from)
        {
            var index = from;

            while (index < steps.Count && !steps[index].Applies)
            {
                index++;
            }

            return index;
        }

        /// <summary>
        /// Returns the groups an account is a member of.
        /// </summary>
        /// <param name="identityId">The account.</param>
        /// <returns>The group ids.</returns>
        private static HashSet<Guid> GroupsOf(Guid identityId)
        {
            var identity = CoreHub.IdentityManager.GetIdentity(identityId);

            return [.. (identity?.GroupMemberships ?? []).Where(x => x.Group is not null).Select(x => x.Group.Id)];
        }

        /// <summary>
        /// Reads an object whatever its classification: approvals are kept about it, not shown.
        /// </summary>
        /// <param name="objectId">The object.</param>
        /// <returns>The object, or <see langword="null"/>.</returns>
        private static ObjectEntity ReadObject(Guid objectId)
        {
            using var unrestricted = CoreHub.SecurityLevelManager?.BeginUnrestricted();

            return CoreHub.ObjectManager.GetObject(objectId);
        }

        /// <summary>
        /// Refuses a policy that is not valid.
        /// </summary>
        /// <param name="policy">The policy.</param>
        /// <exception cref="ArgumentException">The policy is not valid.</exception>
        private void Require(ApprovalPolicy policy)
        {
            var problems = Validate(policy);

            if (problems.Count > 0)
            {
                throw new ArgumentException(string.Join(" ", problems), nameof(policy));
            }
        }

        /// <summary>
        /// Releases the resources of the manager.
        /// </summary>
        public void Dispose()
        {
        }
    }
}
