using KleeneStar.Core.WebManager;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;

namespace KleeneStar.Core.WebApproval
{
    /// <summary>
    /// Which approval policies reach a workspace: its own, and those of the workspaces it
    /// inherits from as far as their access modifiers reach - policies are inherited like classes.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Classes.</b> An inherited policy covers its class and every class derived from it. A
    /// private one covers the objects of its own class only.
    /// </para>
    /// <para>
    /// <b>Replacement.</b> For the objects of a class, a policy takes the place of the one with the
    /// same name further up the chain; a disabled one switches it off there.
    /// </para>
    /// <para>
    /// <b>States.</b> A derived class has a workflow of its own, so the states of an inherited
    /// policy are found in it by their name.
    /// </para>
    /// </remarks>
    internal static class ApprovalInheritance
    {
        /// <summary>
        /// Returns every policy that reaches a workspace.
        /// </summary>
        /// <param name="workspace">The workspace, or <see langword="null"/> for none.</param>
        /// <returns>The policies, the workspace's own first, then those of the closest base.</returns>
        public static IReadOnlyList<ApprovalPolicy> Reaching(Workspace workspace)
        {
            if (workspace is null)
            {
                return [];
            }

            return [.. ClassInheritance.Sources(workspace).SelectMany(source => ModelHub.GetApprovalPolicies(source.Key)
                .Where(x => source.Key == workspace.Id || x.AccessModifier switch
                {
                    WorkspaceAccessModifier.Public => true,
                    WorkspaceAccessModifier.Protected or WorkspaceAccessModifier.Internal => source.Value,
                    _ => false
                }))];
        }

        /// <summary>
        /// Returns the policies that apply to the objects of a class. Disabled ones are part of
        /// the answer.
        /// </summary>
        /// <param name="workspace">The workspace of the objects, or <see langword="null"/>.</param>
        /// <param name="classId">The class of the objects.</param>
        /// <returns>The policies, one per name, the closest one.</returns>
        public static IReadOnlyList<ApprovalPolicy> For(Workspace workspace, Guid classId)
        {
            var policies = Reaching(workspace);

            if (policies.Count == 0)
            {
                return [];
            }

            var classes = new HashSet<Guid>();

            for (Guid? current = classId; current is Guid id && id != Guid.Empty && classes.Add(id);)
            {
                current = CoreHub.ClassManager.GetClass(id)?.InheritedId;
            }

            return [.. policies
                .Where(x => x.ClassId == classId || (x.AccessModifier != WorkspaceAccessModifier.Private && classes.Contains(x.ClassId)))
                .DistinctBy(x => x.Name, StringComparer.OrdinalIgnoreCase)];
        }

        /// <summary>
        /// Finds a state of a policy in the workflow of an object's class: the state itself, or
        /// the one of the same name.
        /// </summary>
        /// <param name="statusId">The state the policy names, or <see langword="null"/>.</param>
        /// <param name="workflowId">The workflow of the object, or <see langword="null"/>.</param>
        /// <returns>The state, or <see langword="null"/> when the workflow has none like it.</returns>
        public static Guid? StateIn(Guid? statusId, Guid? workflowId)
        {
            if (statusId is not Guid id || workflowId is not Guid workflow)
            {
                return null;
            }

            var statuses = CoreHub.WorkflowManager.GetWorkflowWithStructure(workflow)?.Statuses ?? [];

            if (statuses.Any(x => x.Id == id))
            {
                return id;
            }

            return CoreHub.StatusManager.GetStatus(id)?.Name is { } name
                ? statuses.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase))?.Id
                : null;
        }
    }
}
