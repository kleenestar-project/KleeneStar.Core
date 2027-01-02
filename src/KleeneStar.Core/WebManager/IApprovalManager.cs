using KleeneStar.Core.WebApproval;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using WebExpress.WebCore.WebComponent;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// Multi-step approvals: the policies of the workspaces, and the approvals of objects that
    /// follow them.
    /// </summary>
    public interface IApprovalManager : IComponentManager
    {
        /// <summary>
        /// An event that fires when a policy is added.
        /// </summary>
        event EventHandler<ApprovalPolicy> PolicyAdded;

        /// <summary>
        /// An event that fires when a policy is changed.
        /// </summary>
        event EventHandler<ApprovalPolicy> PolicyUpdated;

        /// <summary>
        /// An event that fires when a policy is removed.
        /// </summary>
        event EventHandler<ApprovalPolicy> PolicyRemoved;

        /// <summary>
        /// An event that fires when an approval is requested.
        /// </summary>
        event EventHandler<Approval> ApprovalRequested;

        /// <summary>
        /// An event that fires when an approver decided.
        /// </summary>
        event EventHandler<ApprovalDecision> ApprovalDecided;

        /// <summary>
        /// An event that fires when an approval ended: approved, rejected or withdrawn.
        /// </summary>
        event EventHandler<Approval> ApprovalCompleted;

        /// <summary>
        /// An event that fires when an approval is requested, ends, or a step runs past its
        /// deadline - for whoever reacts to approvals (the automation plugin). An overdue step
        /// fires once per check that finds it overdue; a listener deduplicates by approval and step.
        /// </summary>
        event EventHandler<WebApproval.ApprovalOccurrence> ApprovalOccurred;

        /// <summary>
        /// Returns the policies of a workspace, or of every workspace.
        /// </summary>
        /// <param name="workspaceId">The workspace, or <see langword="null"/>.</param>
        /// <returns>The policies.</returns>
        IReadOnlyList<ApprovalPolicy> GetPolicies(Guid? workspaceId);

        /// <summary>
        /// Returns the policies that reach a workspace: its own and the inherited ones their
        /// access modifiers let through.
        /// </summary>
        /// <param name="workspaceId">The workspace.</param>
        /// <returns>The policies, the workspace's own first.</returns>
        IReadOnlyList<ApprovalPolicy> GetReachingPolicies(Guid workspaceId);

        /// <summary>
        /// Returns the policies that apply to an object: those of its class and the inherited ones
        /// of the classes it derives from. A policy replaces the inherited one of the same name.
        /// Disabled policies are part of the answer.
        /// </summary>
        /// <param name="object">The object.</param>
        /// <returns>The policies.</returns>
        IReadOnlyList<ApprovalPolicy> GetPoliciesFor(Model.Entities.Object @object);

        /// <summary>
        /// Returns a policy.
        /// </summary>
        /// <param name="policyId">The policy.</param>
        /// <returns>The policy, or <see langword="null"/>.</returns>
        ApprovalPolicy GetPolicy(Guid policyId);

        /// <summary>
        /// Checks a policy before it is stored.
        /// </summary>
        /// <param name="policy">The policy.</param>
        /// <returns>The problems; empty when the policy may be stored.</returns>
        IReadOnlyList<string> Validate(ApprovalPolicy policy);

        /// <summary>
        /// Adds a policy.
        /// </summary>
        /// <param name="policy">The policy.</param>
        /// <returns>The manager, for chaining.</returns>
        /// <exception cref="ArgumentException">The policy is not valid.</exception>
        IApprovalManager AddPolicy(ApprovalPolicy policy);

        /// <summary>
        /// Writes the changes of a policy; running approvals keep the steps they were requested with.
        /// </summary>
        /// <param name="policy">The policy.</param>
        /// <returns>The manager, for chaining.</returns>
        /// <exception cref="ArgumentException">The policy is not valid.</exception>
        IApprovalManager UpdatePolicy(ApprovalPolicy policy);

        /// <summary>
        /// Removes a policy; the approvals that followed it stay.
        /// </summary>
        /// <param name="policyId">The policy.</param>
        /// <returns>The manager, for chaining.</returns>
        IApprovalManager RemovePolicy(Guid policyId);

        /// <summary>
        /// Returns the approvals of an object, the newest first.
        /// </summary>
        /// <param name="objectId">The object.</param>
        /// <returns>The approvals with their decisions.</returns>
        IReadOnlyList<Approval> GetApprovals(Guid objectId);

        /// <summary>
        /// Returns the objects whose approvals meet a condition, for a filter that narrows what the
        /// caller may read by them.
        /// </summary>
        /// <param name="condition">The condition; <see cref="ApprovalCondition.Awaiting"/> asks for the acting account.</param>
        /// <param name="policy">The name of the policy the approvals follow, ignoring case, or
        /// <see langword="null"/> for every policy.</param>
        /// <returns>The ids of the objects.</returns>
        IReadOnlySet<Guid> GetObjectIds(ApprovalCondition condition, string policy = null);

        /// <summary>
        /// Returns an approval.
        /// </summary>
        /// <param name="approvalId">The approval.</param>
        /// <returns>The approval with its decisions, or <see langword="null"/>.</returns>
        Approval GetApproval(Guid approvalId);

        /// <summary>
        /// Requests an approval of an object under a policy.
        /// </summary>
        /// <param name="objectId">The object.</param>
        /// <param name="policyId">The policy.</param>
        /// <param name="requesterId">Who asks; empty for a rule or the workflow.</param>
        /// <param name="note">What the requester says, or <see langword="null"/>.</param>
        /// <returns>The approval - already approved when no step applies.</returns>
        /// <exception cref="ApprovalRefusedException">The approval cannot be requested.</exception>
        Approval Request(Guid objectId, Guid policyId, Guid requesterId, string note);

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
        /// <exception cref="Model.ObjectVersionConflictException">The object was changed meanwhile.</exception>
        Approval Decide(Guid approvalId, Guid identityId, ApprovalVerdict verdict, string reason, Guid? expected = null, int? objectVersion = null);

        /// <summary>
        /// Withdraws a pending approval.
        /// </summary>
        /// <param name="approvalId">The approval.</param>
        /// <param name="identityId">Who withdraws it.</param>
        /// <param name="administrator">Whether that one administers the object's workspace;
        /// otherwise only the requester may withdraw.</param>
        /// <returns>The approval.</returns>
        /// <exception cref="ApprovalRefusedException">The approval cannot be withdrawn.</exception>
        Approval Cancel(Guid approvalId, Guid identityId, bool administrator);

        /// <summary>
        /// Returns the steps an approval was requested with.
        /// </summary>
        /// <param name="approval">The approval.</param>
        /// <returns>The steps.</returns>
        IReadOnlyList<ApprovalStep> StepsOf(Approval approval);

        /// <summary>
        /// Determines whether an account may decide the step an approval awaits.
        /// </summary>
        /// <param name="approval">The approval.</param>
        /// <param name="identityId">The account.</param>
        /// <returns><see langword="true"/> for an approver of the step who has not decided it yet.</returns>
        bool IsApprover(Approval approval, Guid identityId);

        /// <summary>
        /// Determines whether an object's latest approval, withdrawn ones aside, is approved -
        /// what the workflow validator <c>approval.granted</c> asks. A policy that had approved
        /// the object and was asked again has to approve again, even when the new request was
        /// withdrawn.
        /// </summary>
        /// <param name="objectId">The object.</param>
        /// <returns><see langword="true"/> when approved.</returns>
        bool IsGranted(Guid objectId);

        /// <summary>
        /// Raises <c>approval.overdue</c> for every step that took longer than it may, once per step.
        /// </summary>
        /// <param name="now">The point in time.</param>
        /// <returns>The overdue steps found.</returns>
        int RaiseOverdue(DateTime now);

        /// <summary>
        /// Subscribes to the workflow, so a policy's request state requests its approval.
        /// </summary>
        void Connect();
    }

    /// <summary>
    /// An approval action that is not possible, with the reason the caller is meant to read.
    /// </summary>
    /// <param name="message">The reason.</param>
    /// <param name="forbidden">Whether the caller lacks the right rather than the request being wrong.</param>
    public sealed class ApprovalRefusedException(string message, bool forbidden = false) : InvalidOperationException(message)
    {
        /// <summary>
        /// Gets whether the caller lacks the right rather than the request being wrong.
        /// </summary>
        public bool Forbidden { get; } = forbidden;
    }
}
