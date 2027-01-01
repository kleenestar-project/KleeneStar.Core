using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// The knowledge bases of the portals: the document classes whose published articles a portal
    /// shows its customers.
    /// </summary>
    public sealed partial class ServicePortalManager
    {
        /// <summary>
        /// Returns the classes whose articles can form the knowledge base of a portal.
        /// </summary>
        /// <param name="callerId">The account.</param>
        /// <returns>The document classes; none for a caller who does not manage.</returns>
        public IReadOnlyList<Class> GetKnowledgeClasses(Guid callerId)
        {
            return !MayManage(callerId)
                ? []
                : [.. CoreHub.ClassManager
                    .GetClasses(new Query<Class>().Where(x => x.Kind == ObjectKind.Document))
                    .Where(HoldsArticles)
                    .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)];
        }

        /// <summary>
        /// Returns the classes that form the knowledge base of a portal at the moment. A class
        /// that was archived, deleted or turned into something else since it was chosen is left
        /// out.
        /// </summary>
        /// <param name="portal">The portal.</param>
        /// <returns>The classes, ordered by name; none for a portal without a knowledge base.</returns>
        public IReadOnlyList<Class> GetKnowledgeClasses(ServicePortal portal)
        {
            return [.. (portal?.KnowledgeClassIds ?? [])
                .Distinct()
                .Select(x => CoreHub.ClassManager.GetClass(x))
                .Where(x => x is not null && HoldsArticles(x))
                .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)];
        }

        /// <summary>
        /// Determines whether the objects of a class are articles a portal can show: written
        /// pages in a workspace in use. A form or a workbook has no reading view in the portal,
        /// and what stands in a personal workspace belongs to its owner.
        /// </summary>
        /// <param name="cls">The class.</param>
        /// <returns><see langword="true"/> when a portal can show its objects.</returns>
        private static bool HoldsArticles(Class cls)
        {
            if (cls.State != ClassState.Active || cls.IsAbstract
                || !string.Equals(cls.Kind, ObjectKind.Document, StringComparison.OrdinalIgnoreCase)
                || !CoreHub.ObjectRendererManager.IsRenderedAs(cls, ObjectRenderer.Prose))
            {
                return false;
            }

            var workspace = CoreHub.WorkspaceManager.GetWorkspace(cls.WorkspaceId);

            return workspace is { Abstract: false, OwnerId: null } && workspace.State != WorkspaceState.Archived;
        }
    }
}
