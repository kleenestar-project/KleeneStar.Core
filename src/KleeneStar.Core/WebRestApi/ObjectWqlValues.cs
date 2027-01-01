using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebPermission;
using KleeneStar.Core.WebQuickfilter;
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
    /// and accounts, and the values of the fields the view forms of the classes show (of a
    /// reference the summaries of the objects it names).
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
                // a record compares as the text it marks (WqlText), the name or a parent's summary
                "summary" or "parent.summary" or "parent" => Objects(request, kind, typed, false),
                "class.name" or "class" => Classes(request, kind).Select(x => x.Name),
                "kind" => kind is null ? Classes(request, null).Select(x => ObjectKind.Normalize(x.Kind)) : [kind],
                "workspace.key" => Workspaces(request).Select(x => x.Key),
                "workspace.name" or "workspace" => Workspaces(request).Select(x => x.Name),
                "securitylevel.name" or "securitylevel" => SecurityLevels(request, kind),
                "creator.name" or "assignee.name" or "updater.name" or "creator" or "assignee" or "updater" => Accounts(),
                _ => Fields(request, kind, typed, path)
            };

            var contained = path.EndsWith("summary") || path == "parent" || IsReference(request, kind, path);

            return values
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Where(x => contained
                    ? x.Contains(typed, StringComparison.OrdinalIgnoreCase)
                    : x.StartsWith(typed, StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase)
                .Take(Limit)
                .ToList();
        }

        /// <summary>
        /// Returns whether an attribute names a reference field of the prompt, whose values are
        /// summaries and searched as such.
        /// </summary>
        /// <param name="request">The request of the prompt, or null.</param>
        /// <param name="kind">The object kind, or null for every kind.</param>
        /// <param name="attribute">The attribute, in lower case.</param>
        /// <returns>True for a reference field.</returns>
        private static bool IsReference(IRequest request, string kind, string attribute)
        {
            return !attribute.Contains('.') && ViewFields(request, kind)
                .Any(x => x.FieldType == FieldType.Reference
                    && string.Equals(ObjectFieldAttributes.NameOf(x.Name), attribute, StringComparison.OrdinalIgnoreCase));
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
        internal static IReadOnlyList<Class> Classes(IRequest request, string kind)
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
        /// Returns the fields the view forms of the prompt's classes show, which the prompt
        /// offers as attributes.
        /// </summary>
        /// <param name="request">The request of the prompt, or null.</param>
        /// <param name="kind">The object kind, or null for every kind.</param>
        /// <returns>The fields, each once.</returns>
        public static IReadOnlyList<Field> ViewFields(IRequest request, string kind)
        {
            var fields = new Dictionary<Guid, Field>();

            foreach (var @class in Classes(request, kind))
            {
                var form = ObjectFormLayout.ResolveStandardForm(@class.Id, FormType.View);

                if (form?.Tabs is null)
                {
                    continue;
                }

                var defined = global::KleeneStar.Core.WebManager.ClassFields.All(@class.Id).ToDictionary(x => x.Id);

                foreach (var placed in form.Tabs.SelectMany(x => ObjectFieldSheet.Flatten(x.Elements)))
                {
                    if (defined.TryGetValue(placed.FieldId, out var field) && ObjectFieldAttributes.IsQueryable(field))
                    {
                        fields.TryAdd(field.Id, field);
                    }
                }
            }

            return [.. fields.Values];
        }

        /// <summary>
        /// Returns the values of the view fields an attribute names: the options of a
        /// selection, the statuses of a workflow, the priorities, the accounts of a user field,
        /// else the values the readable objects of the scope hold. Long texts are not offered.
        /// </summary>
        /// <param name="request">The request of the prompt, or null.</param>
        /// <param name="kind">The object kind, or null for every kind.</param>
        /// <param name="typed">What has been typed of the value so far.</param>
        /// <param name="attribute">The attribute, in lower case.</param>
        /// <returns>The values.</returns>
        private static IEnumerable<string> Fields(IRequest request, string kind, string typed, string attribute)
        {
            if (attribute.Contains('.'))
            {
                return [];
            }

            var fields = ViewFields(request, kind)
                .Where(x => string.Equals(ObjectFieldAttributes.NameOf(x.Name), attribute, StringComparison.OrdinalIgnoreCase))
                .ToList();
            var values = new List<string>();
            var stored = new List<Guid>();
            var references = new List<Guid>();

            foreach (var field in fields)
            {
                switch (field.FieldType)
                {
                    case FieldType.Number or FieldType.Rating or FieldType.Slider or FieldType.Estimate
                        or FieldType.Date or FieldType.Boolean or FieldType.Multiline or FieldType.RichText:
                        break;
                    case FieldType.Workflow:
                        values.AddRange(CoreHub.StatusManager.GetStatuses(new ClassIdParameter(field.ClassId)).Select(x => x.Name));
                        break;
                    case FieldType.Priority:
                        values.AddRange(CoreHub.PriorityManager.GetPriorities(new ClassIdParameter(field.ClassId)).Select(x => x.Name));
                        break;
                    case FieldType.User:
                        values.AddRange(Accounts());
                        break;
                    case FieldType.Reference:
                        references.Add(field.Id);
                        break;
                    default:
                        if (field.Options is { Count: > 0 })
                        {
                            values.AddRange(field.Options);
                        }
                        else
                        {
                            stored.Add(field.Id);
                        }

                        break;
                }
            }

            return values
                .Concat(stored.Count == 0 ? [] : Stored(request, kind, typed, stored))
                .Concat(references.Count == 0 ? [] : Referenced(request, kind, typed, references));
        }

        /// <summary>
        /// Returns the summaries of the objects the references of the readable objects of the
        /// prompt's scope name, as a reference compares as them; only of targets the reader
        /// may read, narrowed in the database by what has been typed.
        /// </summary>
        /// <param name="request">The request of the prompt, or null.</param>
        /// <param name="kind">The object kind, or null for every kind.</param>
        /// <param name="typed">What has been typed of the value so far.</param>
        /// <param name="fieldIds">The reference fields.</param>
        /// <returns>The summaries.</returns>
        private static IEnumerable<string> Referenced(IRequest request, string kind, string typed, List<Guid> fieldIds)
        {
            var candidates = CoreHub.ValueManager
                .GetValues(new Query<Value>().Where(x => fieldIds.Contains(x.FieldId) && x.Data != null && x.Data != "").WithTake(Limit * 50))
                .ToList();
            var objectIds = candidates.Select(x => x.ObjectId).Distinct().ToList();
            var workspaceIds = Workspaces(request).Select(x => x.Id).ToList();
            var readable = CoreHub.ObjectManager
                .GetObjects(new Query<ObjectEntity>().Where(x => objectIds.Contains(x.Id) && workspaceIds.Contains(x.WorkspaceId)))
                .Where(x => kind is null || x.Kind == kind)
                .Select(x => x.Id)
                .ToHashSet();
            var targets = candidates
                .Where(x => readable.Contains(x.ObjectId))
                .SelectMany(x => ObjectFieldAttributes.ReferencedIds(x.Data) ?? [])
                .Distinct()
                .ToList();

            if (targets.Count == 0)
            {
                return [];
            }

            var lower = typed.ToLowerInvariant();
            IQuery<ObjectEntity> query = new Query<ObjectEntity>().Where(x => targets.Contains(x.Id));

            if (lower.Length > 0)
            {
                query = query.Where(x => x.Summary.ToLower().Contains(lower));
            }

            return CoreHub.ObjectManager
                .GetObjects(ContentVisibility.Restrict(query).WithTake(Limit * 5))
                .Select(x => x.Summary)
                .ToList();
        }

        /// <summary>
        /// Returns the values the readable objects of the prompt's scope hold for fields,
        /// a tag list as its tags.
        /// </summary>
        /// <param name="request">The request of the prompt, or null.</param>
        /// <param name="kind">The object kind, or null for every kind.</param>
        /// <param name="typed">What has been typed of the value so far.</param>
        /// <param name="fieldIds">The fields.</param>
        /// <returns>The values.</returns>
        private static IEnumerable<string> Stored(IRequest request, string kind, string typed, List<Guid> fieldIds)
        {
            var lower = typed.ToLowerInvariant();
            var query = new Query<Value>().Where(x => fieldIds.Contains(x.FieldId) && x.Data != null && x.Data != "");

            if (lower.Length > 0)
            {
                query = query.Where(x => x.Data.ToLower().Contains(lower));
            }

            var candidates = CoreHub.ValueManager
                .GetValues(query.WithTake(Limit * 10))
                .ToList();
            var objectIds = candidates.Select(x => x.ObjectId).Distinct().ToList();
            var workspaceIds = Workspaces(request).Select(x => x.Id).ToList();
            var readable = CoreHub.ObjectManager
                .GetObjects(new Query<ObjectEntity>().Where(x => objectIds.Contains(x.Id) && workspaceIds.Contains(x.WorkspaceId)))
                .Where(x => kind is null || x.Kind == kind)
                .Select(x => x.Id)
                .ToHashSet();

            return candidates
                .Where(x => readable.Contains(x.ObjectId))
                .SelectMany(x => x.Data.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                .Select(ObjectFieldAttributes.ToText)
                .Where(x => x is not null && x.Length <= 80);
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
