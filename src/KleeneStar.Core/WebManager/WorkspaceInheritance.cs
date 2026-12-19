using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// The rules of workspace inheritance: which workspace may serve as the base of another, and
    /// how far the access modifier of a base reaches, judged by the tenants both belong to.
    /// </summary>
    /// <remarks>
    /// A derived workspace inherits the classes of its base: they are offered as bases of its own
    /// classes. How far a base reaches is a question of its access modifier and of the tenants:
    /// <list type="bullet">
    /// <item><description><c>Private</c> reaches nobody; a private workspace is no base.</description></item>
    /// <item><description><c>Protected</c> reaches the workspaces derived from it within a shared tenant.</description></item>
    /// <item><description><c>Internal</c> reaches every workspace of a shared tenant.</description></item>
    /// <item><description><c>Public</c> reaches every workspace, across tenants.</description></item>
    /// </list>
    /// Two workspaces share a tenant when their tenant lists overlap, or when neither names a
    /// tenant (both then belong to the installation itself). Inheritance across tenants is
    /// therefore possible only from a public base. A derived workspace may not be more visible
    /// than its base (monotonic visibility), a sealed workspace is no base, and an abstract
    /// workspace cannot be sealed. See <c>kleenestar.workspace.md</c>.
    /// </remarks>
    public static class WorkspaceInheritance
    {
        /// <summary>
        /// Returns how far an access modifier reaches, from private (0) to public (3).
        /// </summary>
        /// <param name="modifier">The access modifier.</param>
        /// <returns>The breadth; a larger value is more visible.</returns>
        public static int Breadth(WorkspaceAccessModifier modifier)
        {
            return modifier switch
            {
                WorkspaceAccessModifier.Protected => 1,
                WorkspaceAccessModifier.Internal => 2,
                WorkspaceAccessModifier.Public => 3,
                _ => 0
            };
        }

        /// <summary>
        /// Determines whether two tenant lists share a tenant.
        /// </summary>
        /// <param name="first">The tenant ids of the first workspace.</param>
        /// <param name="second">The tenant ids of the second workspace.</param>
        /// <returns>
        /// <see langword="true"/> when the lists overlap or when both are empty.
        /// </returns>
        public static bool SharesTenant(IEnumerable<Guid> first, IEnumerable<Guid> second)
        {
            var a = (first ?? []).ToHashSet();
            var b = (second ?? []).ToHashSet();

            return (a.Count == 0 && b.Count == 0) || a.Overlaps(b);
        }

        /// <summary>
        /// Determines whether the structure of a base workspace reaches a workspace that belongs
        /// to the given tenants.
        /// </summary>
        /// <param name="base">The base workspace.</param>
        /// <param name="tenantIds">The tenants of the workspace asking.</param>
        /// <returns><see langword="true"/> when the base's classes reach the workspace.</returns>
        public static bool Reaches(Workspace @base, IEnumerable<Guid> tenantIds)
        {
            if (@base is null)
            {
                return false;
            }

            return @base.AccessModifier switch
            {
                WorkspaceAccessModifier.Public => true,
                WorkspaceAccessModifier.Internal or WorkspaceAccessModifier.Protected => SharesTenant(@base.TenantIds, tenantIds),
                _ => false
            };
        }

        /// <summary>
        /// Determines whether a workspace of the given tenants may inherit from a base.
        /// </summary>
        /// <param name="base">The candidate base.</param>
        /// <param name="tenantIds">The tenants of the inheriting workspace.</param>
        /// <returns><see langword="true"/> when the base is not sealed and reaches the workspace.</returns>
        public static bool MayInherit(Workspace @base, IEnumerable<Guid> tenantIds)
        {
            return @base is not null && !@base.Sealed && Reaches(@base, tenantIds);
        }

        /// <summary>
        /// Checks a workspace as it is about to be stored against the inheritance rules, both
        /// towards its base and towards the workspaces derived from it.
        /// </summary>
        /// <param name="proposed">
        /// The workspace with its proposed values: id, abstract and sealed flags, access
        /// modifier, base and tenants. Its <see cref="Workspace.Tenants"/> must be the proposed
        /// assignment.
        /// </param>
        /// <param name="resolve">Reads a stored workspace by id, with its tenants.</param>
        /// <param name="derived">The stored workspaces whose base is the proposed one.</param>
        /// <returns>The refusals as pairs of internationalization key and argument; empty when the workspace is valid.</returns>
        public static IReadOnlyList<(string Key, string Argument)> Check
        (
            Workspace proposed,
            Func<Guid, Workspace> resolve,
            IEnumerable<Workspace> derived
        )
        {
            ArgumentNullException.ThrowIfNull(proposed);
            ArgumentNullException.ThrowIfNull(resolve);

            var refusals = new List<(string, string)>();

            if (proposed.Abstract && proposed.Sealed)
            {
                refusals.Add(("kleenestar.core:workspace.abstract.validation.sealed", null));
            }

            if (proposed.InheritedId is Guid baseId && baseId != Guid.Empty)
            {
                var @base = resolve(baseId);

                if (@base is null)
                {
                    refusals.Add(("kleenestar.core:workspace.inherited.validation.missing", null));
                }
                else if (IsCycle(proposed.Id, @base, resolve))
                {
                    refusals.Add(("kleenestar.core:workspace.inherited.validation.cycle", @base.Name));
                }
                else if (@base.Sealed)
                {
                    refusals.Add(("kleenestar.core:workspace.inherited.validation.sealed", @base.Name));
                }
                else if (@base.AccessModifier == WorkspaceAccessModifier.Private)
                {
                    refusals.Add(("kleenestar.core:workspace.inherited.validation.private", @base.Name));
                }
                else if (!Reaches(@base, proposed.TenantIds))
                {
                    refusals.Add(("kleenestar.core:workspace.inherited.validation.tenant", @base.Name));
                }
                else if (Breadth(proposed.AccessModifier) > Breadth(@base.AccessModifier))
                {
                    refusals.Add(("kleenestar.core:workspace.inherited.validation.broader", @base.Name));
                }
            }

            // the workspaces derived from this one must still be able to inherit from it
            foreach (var child in derived ?? [])
            {
                if (child is null || child.Id == proposed.Id)
                {
                    continue;
                }

                if (proposed.Sealed
                    || !Reaches(proposed, child.TenantIds)
                    || Breadth(child.AccessModifier) > Breadth(proposed.AccessModifier))
                {
                    refusals.Add(("kleenestar.core:workspace.derived.validation.conflict", child.Name));
                }
            }

            return refusals;
        }

        /// <summary>
        /// Determines whether making the given base the base of a workspace would close a
        /// circle: the base is the workspace itself or derives from it.
        /// </summary>
        /// <param name="workspaceId">The workspace that is to inherit.</param>
        /// <param name="base">The proposed base.</param>
        /// <param name="resolve">Reads a stored workspace by id.</param>
        /// <returns><see langword="true"/> for a circle.</returns>
        private static bool IsCycle(Guid workspaceId, Workspace @base, Func<Guid, Workspace> resolve)
        {
            var visited = new HashSet<Guid>();
            var current = @base;

            while (current is not null && visited.Add(current.Id))
            {
                if (current.Id == workspaceId)
                {
                    return true;
                }

                current = current.InheritedId is Guid next && next != Guid.Empty ? resolve(next) : null;
            }

            // a chain that runs into itself without passing the workspace is legacy data; it is
            // not this workspace's circle
            return false;
        }
    }
}
