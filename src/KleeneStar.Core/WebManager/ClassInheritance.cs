using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// Determines which class definitions and fields reach a derived class.
    /// </summary>
    /// <remarks>
    /// Every method that depends on workspaces takes an optional resolver, so a workspace or class
    /// that is about to be stored can be judged before it is written. Without one the stored
    /// workspaces are read through <see cref="CoreHub.WorkspaceManager"/>.
    /// </remarks>
    internal static class ClassInheritance
    {
        /// <summary>
        /// The refusal of a base that does not exist or that the caller cannot read.
        /// </summary>
        public const string Missing = "kleenestar.core:class.inherited.validation.missing";

        /// <summary>
        /// The refusal of a base that derives from the receiving class.
        /// </summary>
        public const string Cycle = "kleenestar.core:class.inherited.validation.cycle";

        /// <summary>
        /// The refusal of a sealed base.
        /// </summary>
        public const string Sealed = "kleenestar.core:class.inherited.validation.sealed";

        /// <summary>
        /// The refusal of a private base.
        /// </summary>
        public const string Private = "kleenestar.core:class.inherited.validation.private";

        /// <summary>
        /// The refusal of a base whose workspace does not reach the receiving workspace.
        /// </summary>
        public const string Workspace = "kleenestar.core:class.inherited.validation.workspace";

        /// <summary>
        /// The refusal of a protected or internal base in another tenant.
        /// </summary>
        public const string Tenant = "kleenestar.core:class.inherited.validation.tenant";

        /// <summary>
        /// The refusal of a receiving class that is more visible than its base.
        /// </summary>
        public const string Broader = "kleenestar.core:class.inherited.validation.broader";

        /// <summary>
        /// Lists the workspace and its eligible ancestors with their tenant relationship to the workspace.
        /// </summary>
        /// <remarks>
        /// The walk stops at the first ancestor the chain cannot pass: a sealed or private one, one
        /// that does not reach the workspace before it, or one less visible than it. Selections
        /// that do not offer bases use <see cref="Ancestors"/> instead.
        /// </remarks>
        /// <param name="workspace">The workspace receiving the definitions.</param>
        /// <param name="resolveWorkspace">Reads a workspace by id; null reads the stored workspaces.</param>
        /// <returns>Whether each eligible workspace shares a tenant with the receiving workspace.</returns>
        public static IReadOnlyDictionary<Guid, bool> Sources(Model.Entities.Workspace workspace, Func<Guid, Model.Entities.Workspace> resolveWorkspace = null)
        {
            resolveWorkspace ??= CoreHub.WorkspaceManager.GetWorkspace;
            var sources = new Dictionary<Guid, bool> { [workspace.Id] = true };
            var tenants = workspace.TenantIds;
            var current = workspace;
            var visited = new HashSet<Guid> { current.Id };

            while (current.InheritedId is Guid id && id != Guid.Empty && visited.Add(id))
            {
                var ancestor = resolveWorkspace(id);
                if (!WorkspaceInheritance.MayInherit(ancestor, current.TenantIds)
                    || WorkspaceInheritance.Breadth(current.AccessModifier) > WorkspaceInheritance.Breadth(ancestor.AccessModifier))
                {
                    break;
                }

                if (WorkspaceInheritance.Reaches(ancestor, tenants))
                {
                    sources[id] = WorkspaceInheritance.SharesTenant(ancestor.TenantIds, tenants);
                }

                current = ancestor;
            }

            return sources;
        }

        /// <summary>
        /// Lists the workspace and every ancestor whose access modifier and tenants reach it.
        /// </summary>
        /// <remarks>
        /// Unlike <see cref="Sources"/> an ancestor that does not reach the workspace is skipped
        /// and the walk goes on beyond it. The parent and allowed-children selections offer the
        /// classes of these workspaces.
        /// </remarks>
        /// <param name="workspace">The workspace asking.</param>
        /// <returns>The workspace first, then the reaching ancestors from the closest one.</returns>
        public static IReadOnlyList<Guid> Ancestors(Model.Entities.Workspace workspace)
        {
            var tenants = workspace.TenantIds;
            var visited = new HashSet<Guid> { workspace.Id };
            var allowed = new List<Guid> { workspace.Id };
            var next = workspace.InheritedId;

            while (next is Guid id && id != Guid.Empty && visited.Add(id))
            {
                var ancestor = CoreHub.WorkspaceManager.GetWorkspace(id);
                if (ancestor is null)
                {
                    break;
                }

                if (WorkspaceInheritance.Reaches(ancestor, tenants))
                {
                    allowed.Add(id);
                }

                next = ancestor.InheritedId;
            }

            return allowed;
        }

        /// <summary>
        /// Resolves the valid part of a class chain and reports whether it ends at a root.
        /// </summary>
        /// <param name="target">The stored or proposed receiving class.</param>
        /// <param name="resolve">The function that loads each base class.</param>
        /// <param name="complete">Whether every link is valid and the chain reaches a root.</param>
        /// <param name="resolveWorkspace">Reads a workspace by id; null reads the stored workspaces.</param>
        /// <returns>The reachable definitions in order of precedence.</returns>
        public static IReadOnlyDictionary<Guid, Class> Resolve(Class target, Func<Guid, Class> resolve, out bool complete,
            Func<Guid, Model.Entities.Workspace> resolveWorkspace = null)
        {
            return Resolve(target, resolve, out complete, out _, out _, resolveWorkspace);
        }

        /// <summary>
        /// Resolves the valid part of a class chain and names the link that ends it early.
        /// </summary>
        /// <param name="target">The stored or proposed receiving class.</param>
        /// <param name="resolve">The function that loads each base class.</param>
        /// <param name="complete">Whether every link is valid and the chain reaches a root.</param>
        /// <param name="refusal">
        /// The internationalization key of the first invalid link, or null for a complete chain.
        /// </param>
        /// <param name="refused">
        /// The class the refusal names: the base that cannot be inherited, or the class that
        /// leads back into the chain; null for a missing base.
        /// </param>
        /// <param name="resolveWorkspace">Reads a workspace by id; null reads the stored workspaces.</param>
        /// <returns>The reachable definitions in order of precedence.</returns>
        public static IReadOnlyDictionary<Guid, Class> Resolve(Class target, Func<Guid, Class> resolve, out bool complete,
            out string refusal, out Class refused, Func<Guid, Model.Entities.Workspace> resolveWorkspace = null)
        {
            var classes = new Dictionary<Guid, Class>();
            complete = false;
            refusal = null;
            refused = null;
            if (target is null)
            {
                return classes;
            }

            var current = target;
            classes.Add(current.Id, current);
            while (current.InheritedId is Guid id && id != Guid.Empty)
            {
                if (classes.ContainsKey(id))
                {
                    refusal = Cycle;
                    refused = current;
                    return classes;
                }

                if (resolve(id) is not { } parent)
                {
                    refusal = Missing;
                    return classes;
                }

                refusal = Refusal(parent, current, resolveWorkspace);
                if (refusal is null && current.WorkspaceId != target.WorkspaceId)
                {
                    refusal = Refusal(parent, target, resolveWorkspace);
                }

                if (refusal is not null)
                {
                    refused = parent;
                    return classes;
                }

                classes.Add(id, parent);
                current = parent;
            }

            complete = true;
            return classes;
        }

        /// <summary>
        /// Determines whether two classes belong to the same tenant scope.
        /// </summary>
        /// <param name="source">The class defining the member.</param>
        /// <param name="target">The class inheriting the member.</param>
        /// <param name="resolveWorkspace">Reads a workspace by id; null reads the stored workspaces.</param>
        /// <returns>True when both classes belong to one workspace or share a tenant.</returns>
        public static bool SharesTenant(Class source, Class target, Func<Guid, Model.Entities.Workspace> resolveWorkspace = null)
        {
            resolveWorkspace ??= CoreHub.WorkspaceManager.GetWorkspace;
            return source.WorkspaceId == target.WorkspaceId
                || (resolveWorkspace(source.WorkspaceId) is { } first
                    && resolveWorkspace(target.WorkspaceId) is { } second
                    && WorkspaceInheritance.SharesTenant(first.TenantIds, second.TenantIds));
        }

        /// <summary>
        /// Determines whether a member reaches a derived class across the given tenant boundary.
        /// </summary>
        /// <param name="modifier">The access modifier of the definition.</param>
        /// <param name="shared">Whether both workspaces share a tenant.</param>
        /// <returns>True when the definition is inheritable in this scope.</returns>
        public static bool Reaches(AccessModifier modifier, bool shared)
        {
            return modifier == AccessModifier.Public
                || (shared && modifier is AccessModifier.Protected or AccessModifier.Internal);
        }

        /// <summary>
        /// Determines whether a base class can supply definitions to the receiving class.
        /// </summary>
        /// <param name="source">The candidate base class.</param>
        /// <param name="target">The receiving class.</param>
        /// <param name="resolveWorkspace">Reads a workspace by id; null reads the stored workspaces.</param>
        /// <returns>True when the workspace, tenant and visibility rules allow inheritance.</returns>
        public static bool MayInherit(Class source, Class target, Func<Guid, Model.Entities.Workspace> resolveWorkspace = null)
        {
            return Refusal(source, target, resolveWorkspace) is null;
        }

        /// <summary>
        /// Names the rule that keeps a base class from supplying definitions to the receiving class.
        /// </summary>
        /// <param name="source">The candidate base class.</param>
        /// <param name="target">The receiving class.</param>
        /// <param name="resolveWorkspace">Reads a workspace by id; null reads the stored workspaces.</param>
        /// <returns>The internationalization key of the refusal, or null when inheritance is allowed.</returns>
        public static string Refusal(Class source, Class target, Func<Guid, Model.Entities.Workspace> resolveWorkspace = null)
        {
            if (source.Id == target.Id)
            {
                return Cycle;
            }

            if (source.Sealed)
            {
                return Sealed;
            }

            if (source.AccessModifier == AccessModifier.Private)
            {
                return Private;
            }

            var shared = true;
            if (source.WorkspaceId != target.WorkspaceId)
            {
                resolveWorkspace ??= CoreHub.WorkspaceManager.GetWorkspace;
                if (resolveWorkspace(target.WorkspaceId) is not { } workspace
                    || !Sources(workspace, resolveWorkspace).TryGetValue(source.WorkspaceId, out shared))
                {
                    return Workspace;
                }
            }

            if (!Reaches(source.AccessModifier, shared))
            {
                return Tenant;
            }

            return Breadth(target.AccessModifier) > Breadth(source.AccessModifier) ? Broader : null;
        }

        /// <summary>
        /// Lists every class that derives from the given class, directly or through other classes.
        /// </summary>
        /// <param name="classId">The base class.</param>
        /// <returns>The stored descendants, closest first.</returns>
        public static IReadOnlyList<Class> Descendants(Guid classId)
        {
            var result = new List<Class>();
            var visited = new HashSet<Guid> { classId };
            var frontier = new Queue<Guid>([classId]);

            while (frontier.TryDequeue(out var parentId))
            {
                Guid? id = parentId;
                foreach (var child in CoreHub.ClassManager.GetClasses(new Query<Class>().Where(x => x.InheritedId == id)))
                {
                    if (visited.Add(child.Id))
                    {
                        result.Add(child);
                        frontier.Enqueue(child.Id);
                    }
                }
            }

            return result;
        }

        /// <summary>
        /// Lists the stored classes that would lose a base class or an inherited field if a
        /// workspace were stored with the proposed values.
        /// </summary>
        /// <remarks>
        /// The modifier, sealed flag, base and tenants of a workspace decide only whether
        /// definitions cross a workspace boundary, so only classes whose chain spans more than
        /// one workspace are compared. A class whose stored chain is already incomplete is
        /// judged by what it receives now.
        /// </remarks>
        /// <param name="proposed">The workspace with its proposed values and tenants.</param>
        /// <returns>The classes whose inherited structure the change would cut off.</returns>
        public static IReadOnlyList<Class> Broken(Model.Entities.Workspace proposed)
        {
            ArgumentNullException.ThrowIfNull(proposed);
            Model.Entities.Workspace resolveWorkspace(Guid id) => id == proposed.Id ? proposed : CoreHub.WorkspaceManager.GetWorkspace(id);
            var result = new List<Class>();

            foreach (var item in CoreHub.ClassManager.GetClasses(new Query<Class>().Where(x => x.InheritedId != null)))
            {
                var before = Resolve(item, CoreHub.ClassManager.GetClass, out _);
                if (before.Values.All(x => x.WorkspaceId == item.WorkspaceId))
                {
                    continue;
                }

                var after = Resolve(item, CoreHub.ClassManager.GetClass, out _, resolveWorkspace);
                if (after.Count < before.Count)
                {
                    result.Add(item);
                    continue;
                }

                var kept = ClassFields.Visible(after, item.Id, resolveWorkspace).Select(x => x.Id).ToHashSet();
                if (ClassFields.Visible(before, item.Id).Any(x => !kept.Contains(x.Id)))
                {
                    result.Add(item);
                }
            }

            return result;
        }

        /// <summary>
        /// Ranks the visibility of a class independently of the stored enumeration values.
        /// </summary>
        /// <param name="modifier">The class access modifier.</param>
        /// <returns>The visibility rank, starting with private.</returns>
        public static int Breadth(AccessModifier modifier)
        {
            return modifier switch
            {
                AccessModifier.Protected => 1,
                AccessModifier.Internal => 2,
                AccessModifier.Public => 3,
                _ => 0
            };
        }
    }
}
