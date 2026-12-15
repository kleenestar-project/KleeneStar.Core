using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebPermission;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// Suggests the values an attribute of an object query is compared with, read from the
    /// database: keys and summaries of objects, names of classes, workspaces, security levels
    /// and accounts.
    /// </summary>
    /// <remarks>
    /// Only the attribute paths listed here answer, so no other column of a record (an
    /// account's address or credentials) is ever offered. Every read is the reader's:
    /// objects through <see cref="ContentVisibility"/> and the <c>ObjectManager</c>, which
    /// applies the security levels, workspaces through their read permission, classes
    /// through the read permission of their objects. The scope is the prompt's: the
    /// workspace the route names, or every workspace the reader may read, and the prompt's
    /// object kind, if it has one.
    /// </remarks>
    public static class ObjectWqlValues
    {
        /// <summary>
        /// The most values one suggestion offers.
        /// </summary>
        public const int Limit = 20;

        /// <summary>
        /// Returns the values of an attribute that begin with the prefix (summaries: that
        /// contain it, as summaries are searched with <c>~</c>), at most <see cref="Limit"/>.
        /// </summary>
        /// <param name="request">The request of the prompt, or null.</param>
        /// <param name="kind">The object kind the prompt queries, or null for every kind.</param>
        /// <param name="prefix">What has been typed of the value so far.</param>
        /// <param name="attribute">The attribute path the value is compared with.</param>
        /// <returns>The values; empty for an attribute without database values.</returns>
        public static IEnumerable<string> Suggest(IRequest request, string kind, string prefix, string attribute)
        {
            var path = (attribute ?? "").Trim().ToLowerInvariant();
            var typed = (prefix ?? "").Trim();

            var values = path switch
            {
                "key" or "parent.key" => Objects(request, kind, typed, true),
                "summary" or "parent.summary" => Objects(request, kind, typed, false),
                "class.name" => Classes(request, kind).Select(x => x.Name),
                "workspace.key" => Workspaces(request).Select(x => x.Key),
                "workspace.name" => Workspaces(request).Select(x => x.Name),
                "securitylevel.name" => SecurityLevels(request, kind),
                "creator.name" or "assignee.name" or "updater.name" => Accounts(),
                _ => []
            };

            return values
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Where(x => path.EndsWith("summary")
                    ? x.Contains(typed, StringComparison.OrdinalIgnoreCase)
                    : x.StartsWith(typed, StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase)
                .Take(Limit)
                .ToList();
        }

        /// <summary>
        /// Returns the workspaces of the prompt: the one the route names, or every active
        /// workspace the reader may read.
        /// </summary>
        /// <param name="request">The request of the prompt, or null.</param>
        /// <returns>The workspaces.</returns>
        private static IReadOnlyList<Workspace> Workspaces(IRequest request)
        {
            var key = request?.GetParameter<WorkspaceKeyParameter>()?.Value;

            if (!string.IsNullOrWhiteSpace(key))
            {
                var workspace = CoreHub.WorkspaceManager.GetWorkspaceByKey(key);

                return workspace is not null && workspace.State == WorkspaceState.Active && ContentVisibility.MayRead(workspace.Id)
                    ? [workspace]
                    : [];
            }

            return CoreHub.WorkspaceManager
                .GetWorkspaces(ContentVisibility.Restrict(new Query<Workspace>()))
                .Where(x => x.State == WorkspaceState.Active)
                .ToList();
        }

        /// <summary>
        /// Returns the classes of the prompt's workspaces and kind whose objects the reader may read.
        /// </summary>
        /// <param name="request">The request of the prompt, or null.</param>
        /// <param name="kind">The object kind, or null for every kind.</param>
        /// <returns>The classes.</returns>
        private static IReadOnlyList<Class> Classes(IRequest request, string kind)
        {
            var workspaceIds = Workspaces(request).Select(x => x.Id).ToHashSet();

            return CoreHub.ClassManager
                .GetClasses(new Query<Class>())
                .Where(x => workspaceIds.Contains(x.WorkspaceId))
                .Where(x => kind is null || string.Equals(x.Kind, kind, StringComparison.OrdinalIgnoreCase))
                .Where(x => ContentVisibility.MayReadObjectsOf(x.Id))
                .ToList();
        }

        /// <summary>
        /// Returns the names of the security levels defined for the prompt's classes.
        /// </summary>
        /// <param name="request">The request of the prompt, or null.</param>
        /// <param name="kind">The object kind, or null for every kind.</param>
        /// <returns>The names.</returns>
        private static IEnumerable<string> SecurityLevels(IRequest request, string kind)
        {
            return Classes(request, kind)
                .SelectMany(x => CoreHub.SecurityLevelManager.GetSecurityLevels(new ClassIdParameter(x.Id)))
                .Select(x => x.Name)
                .ToList();
        }

        /// <summary>
        /// Returns the names of the active accounts, which an object names as its creator,
        /// assignee or last editor.
        /// </summary>
        /// <returns>The names.</returns>
        private static IEnumerable<string> Accounts()
        {
            return CoreHub.IdentityManager
                .GetIdentities(new Query<Identity>())
                .Where(x => x.State == IdentityState.Active)
                .Select(x => x.Name)
                .ToList();
        }

        /// <summary>
        /// Returns keys or summaries of the objects the reader may read in the prompt's
        /// workspaces and kind, the most recently changed first, narrowed in the database.
        /// </summary>
        /// <param name="request">The request of the prompt, or null.</param>
        /// <param name="kind">The object kind, or null for every kind.</param>
        /// <param name="typed">What has been typed of the value so far.</param>
        /// <param name="keys">True for keys (which begin with it), false for summaries (which contain it).</param>
        /// <returns>The keys or summaries.</returns>
        private static IEnumerable<string> Objects(IRequest request, string kind, string typed, bool keys)
        {
            var workspaceIds = Workspaces(request).Select(x => x.Id).ToList();

            if (workspaceIds.Count == 0)
            {
                return [];
            }

            var lower = typed.ToLowerInvariant();
            IQuery<ObjectEntity> query = new Query<ObjectEntity>()
                .Where(x => workspaceIds.Contains(x.WorkspaceId))
                .Where(x => x.State == WorkspaceState.Active);

            if (kind is not null)
            {
                query = query.Where(x => x.Kind == kind);
            }

            if (lower.Length > 0)
            {
                query = keys
                    ? query.Where(x => x.Key.ToLower().StartsWith(lower))
                    : query.Where(x => x.Summary.ToLower().Contains(lower));
            }

            query = ContentVisibility.Restrict(query)
                .OrderByDesc(x => x.Updated)
                .WithTake(Limit * 5);

            return CoreHub.ObjectManager
                .GetObjects(query)
                .Select(x => keys ? x.Key : x.Summary)
                .ToList();
        }
    }
}
