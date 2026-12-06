using KleeneStar.Core.WebQuickfilter;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebMessage;

using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebHierarchy
{
    /// <summary>
    /// Offers the hierarchy paths of a view to its Quickhierarchy chip, resolves the one a table
    /// request names and checks a path before it is stored.
    /// </summary>
    /// <remarks>
    /// Every table that offers hierarchy paths calls the same three places - the options its
    /// <c>?arrange</c> answer lists, the path its <c>h</c> parameter names, and the check the
    /// path dialog runs - so they live here rather than in each endpoint.
    /// </remarks>
    public static class HierarchyPathSupport
    {
        /// <summary>
        /// The number of levels a path may hold. Deeper paths read as a puzzle rather than a
        /// table, and the presets need two.
        /// </summary>
        public const int MaxLevels = 6;

        /// <summary>
        /// The number of folders a path may hold.
        /// </summary>
        public const int MaxFolders = 8;

        /// <summary>
        /// The number of rules a level may hold.
        /// </summary>
        public const int MaxRules = 8;

        /// <summary>
        /// The longest name a path may carry.
        /// </summary>
        public const int MaxNameLength = 256;

        /// <summary>
        /// Returns the options of a view's chip: the presets, then the paths the caller defined
        /// and those others shared. Only the caller's own paths are marked editable.
        /// </summary>
        /// <param name="viewKey">The view.</param>
        /// <param name="contextKey">The context narrowing the view (a workspace key, an insight).</param>
        /// <param name="request">The request.</param>
        /// <returns>The options as <c>{ id, label, icon, custom }</c>.</returns>
        public static IEnumerable<object> Options(string viewKey, string contextKey, IRequest request)
        {
            // the chip lists the options under these headings, in this order
            var builtIn = I18N.Translate(request, "kleenestar.core:hierarchypath.section.builtin");
            var mine = I18N.Translate(request, "kleenestar.core:hierarchypath.section.mine");
            var shared = I18N.Translate(request, "kleenestar.core:hierarchypath.section.shared");

            foreach (var preset in HierarchyPathPresets.All)
            {
                yield return new
                {
                    id = preset.Id,
                    label = I18N.Translate(request, preset.Label),
                    icon = preset.Icon,
                    custom = false,
                    section = builtIn
                };
            }

            var identityId = CoreHub.SessionManager.GetCurrentIdentityId(request);

            var paths = CoreHub.HierarchyPathManager.GetVisibleHierarchyPaths(viewKey, contextKey, identityId).ToList();

            // the caller's own paths first, then those somebody shared, so each section is one block
            foreach (var path in paths.OrderBy(x => identityId != Guid.Empty && x.OwnerId == identityId ? 0 : 1))
            {
                var own = identityId != Guid.Empty && path.OwnerId == identityId;

                yield return new
                {
                    id = path.OptionId,
                    // the name is what its author typed, so it is not a translation key
                    label = path.Name,
                    // a path somebody else shared is marked, because the chip otherwise gives no
                    // clue why it offers a path the caller never defined
                    icon = own ? "route" : "users",
                    custom = own,
                    section = own ? mine : shared
                };
            }
        }

        /// <summary>
        /// Answers the <c>?arrange</c> request of a table: the hierarchy paths, and no sorts or
        /// groupings, since the table sorts by its columns.
        /// </summary>
        /// <param name="viewKey">The view.</param>
        /// <param name="contextKey">The context narrowing the view.</param>
        /// <param name="request">The request.</param>
        /// <returns>The response.</returns>
        public static IResponse Arrange(string viewKey, string contextKey, IRequest request)
        {
            return new RestApiArrangeResult
            {
                Definitions = new
                {
                    sorts = Array.Empty<object>(),
                    groupings = Array.Empty<object>(),
                    hierarchies = Options(viewKey, contextKey, request).ToList()
                }
            }.ToResponse();
        }

        /// <summary>
        /// Returns the path an option id names, as far as the caller may use it: a preset, the
        /// caller's own path of the view, or one shared in it.
        /// </summary>
        /// <param name="optionId">The option id the table request carries.</param>
        /// <param name="viewKey">The view the path must belong to.</param>
        /// <param name="request">The request.</param>
        /// <returns>The path, or null for none (the flat list).</returns>
        public static HierarchyPathDefinition Resolve(string optionId, string viewKey, IRequest request)
        {
            if (string.IsNullOrWhiteSpace(optionId) || optionId == "null")
            {
                return null;
            }

            var preset = HierarchyPathPresets.Get(optionId);

            if (preset is not null)
            {
                // the flat preset carries no levels, so it answers the flat list
                return preset.Definition;
            }

            var path = Find(optionId, viewKey);

            if (path is null)
            {
                return null;
            }

            var identityId = CoreHub.SessionManager.GetCurrentIdentityId(request);

            return IsVisibleTo(path, identityId, Principals(identityId))
                ? HierarchyPathDefinition.Parse(path.Levels)
                : null;
        }

        /// <summary>
        /// Returns the ids a path shared with somebody may name to reach the identity: the
        /// identity itself, its groups, and the built-in groups whose membership is implicit -
        /// signed-in accounts for anybody signed in, anonymous visitors for everybody.
        /// </summary>
        /// <param name="identityId">The identity, <see cref="Guid.Empty"/> for nobody.</param>
        /// <returns>The ids.</returns>
        public static IReadOnlySet<Guid> Principals(Guid identityId)
        {
            var principals = new HashSet<Guid> { Group.AnonymousId };
            var identity = identityId == Guid.Empty ? null : CoreHub.IdentityManager?.GetIdentity(identityId);

            if (identity is null)
            {
                return principals;
            }

            principals.Add(identityId);
            principals.Add(Group.AuthenticatedId);

            foreach (var membership in identity.GroupMemberships ?? [])
            {
                if (membership.Group?.Id is { } groupId)
                {
                    principals.Add(groupId);
                }
            }

            return principals;
        }

        /// <summary>
        /// Returns whether a stored path is offered to an identity: to its owner, and to the
        /// accounts and groups it is shared with.
        /// </summary>
        /// <param name="path">The path.</param>
        /// <param name="identityId">The identity, <see cref="Guid.Empty"/> for nobody.</param>
        /// <param name="principals">The ids reaching the identity (<see cref="Principals"/>).</param>
        /// <returns>Whether the path is offered.</returns>
        public static bool IsVisibleTo(HierarchyPath path, Guid identityId, IReadOnlySet<Guid> principals)
        {
            if (path is null)
            {
                return false;
            }

            if (identityId != Guid.Empty && path.OwnerId == identityId)
            {
                return true;
            }

            return (path.SharedWith ?? []).Any(x => principals?.Contains(x) == true);
        }

        /// <summary>
        /// Returns the name a path created as a placeholder starts with: the base name, or - when
        /// one of the names taken already reads so - the base name with the lowest free number
        /// from 2 on, compared ignoring case.
        /// </summary>
        /// <param name="baseName">The base name, for example <i>New hierarchy path</i>.</param>
        /// <param name="taken">The names of the owner's paths in the same view and context.</param>
        /// <returns>The name.</returns>
        public static string PlaceholderName(string baseName, IEnumerable<string> taken)
        {
            var names = new HashSet<string>((taken ?? []).Where(x => x is not null).Select(x => x.Trim()), StringComparer.CurrentCultureIgnoreCase);
            var name = string.IsNullOrWhiteSpace(baseName) ? "New hierarchy path" : baseName.Trim();

            if (!names.Contains(name))
            {
                return name;
            }

            for (var number = 2; ; number++)
            {
                var candidate = $"{name} {number}";

                if (!names.Contains(candidate))
                {
                    return candidate;
                }
            }
        }

        /// <summary>
        /// Keeps of the submitted recipients those that exist: accounts other than the owner, and
        /// groups. The signed-in users are a group by definition (implicit membership), so they
        /// are kept without a lookup; the anonymous group is dropped, since nobody signed in is
        /// offered no path to share.
        /// </summary>
        /// <param name="ids">The submitted ids.</param>
        /// <param name="ownerId">The owner, who needs no share.</param>
        /// <returns>The recipients, in the order submitted.</returns>
        public static List<Guid> Recipients(IEnumerable<Guid> ids, Guid ownerId)
        {
            var result = new List<Guid>();

            foreach (var id in ids ?? [])
            {
                if (id == Guid.Empty || id == ownerId || result.Contains(id))
                {
                    continue;
                }

                if (id == Group.AnonymousId)
                {
                    continue;
                }

                if (id == Group.AuthenticatedId
                    || CoreHub.GroupManager?.GetGroup(id) is not null
                    || CoreHub.IdentityManager?.GetIdentity(id) is not null)
                {
                    result.Add(id);
                }
            }

            return result;
        }

        /// <summary>
        /// Returns the stored path an option id names, provided it belongs to the view.
        /// </summary>
        /// <param name="optionId">The option id, or the bare id.</param>
        /// <param name="viewKey">The view the path must belong to; null accepts any.</param>
        /// <returns>The path, or null.</returns>
        public static HierarchyPath Find(string optionId, string viewKey)
        {
            var id = HierarchyPath.ParseOptionId(optionId) ?? (Guid.TryParse(optionId, out var bare) ? bare : null);

            if (id is null)
            {
                return null;
            }

            var path = CoreHub.HierarchyPathManager.GetHierarchyPath(id.Value);

            return path is not null && (viewKey is null || string.Equals(path.ViewKey, viewKey, StringComparison.OrdinalIgnoreCase))
                ? path
                : null;
        }

        /// <summary>
        /// Checks a path before it is stored and returns why it is refused.
        /// </summary>
        /// <param name="name">The name of the path.</param>
        /// <param name="definition">The folders of the path with their levels.</param>
        /// <param name="relationTypeExists">
        /// Answers whether a relation type exists; null asks the relation type catalog.
        /// </param>
        /// <returns>
        /// The internationalization keys of the reasons, empty when the path may be stored.
        /// </returns>
        public static IReadOnlyList<string> Validate
        (
            string name,
            HierarchyPathDefinition definition,
            Func<string, bool> relationTypeExists = null
        )
        {
            relationTypeExists ??= key => CoreHub.ObjectRelationTypeManager.GetRelationType(key) is not null;

            var errors = new List<string>();

            if (string.IsNullOrWhiteSpace(name))
            {
                errors.Add("kleenestar.core:hierarchypath.error.name");
            }
            else if (name.Trim().Length > MaxNameLength)
            {
                errors.Add("kleenestar.core:hierarchypath.error.namelength");
            }

            var folders = (definition?.Folders ?? []).Where(x => x is not null).ToList();

            if (folders.Count == 0)
            {
                errors.Add("kleenestar.core:hierarchypath.error.nolevel");

                return errors;
            }

            if (folders.Count > MaxFolders)
            {
                errors.Add("kleenestar.core:hierarchypath.error.folders");
            }

            foreach (var folder in folders)
            {
                // the table names a folder only when the path has several, so only then it needs a name
                if (folders.Count > 1 && string.IsNullOrWhiteSpace(folder.Name))
                {
                    errors.Add("kleenestar.core:hierarchypath.error.foldername");
                }
                else if (folder.Name?.Trim().Length > MaxNameLength)
                {
                    errors.Add("kleenestar.core:hierarchypath.error.namelength");
                }

                ValidateLevels(folder.Levels ?? [], relationTypeExists, errors);

                // a filter only has to make sense for one kind of row, since the other passes it
                if (!string.IsNullOrWhiteSpace(folder.Wql) &&
                    !WqlFilter.TryValidate<ObjectEntity>(folder.Wql, out _) &&
                    !WqlFilter.TryValidate<Class>(folder.Wql, out _))
                {
                    errors.Add("kleenestar.core:hierarchypath.error.wql");
                }
            }

            return [.. errors.Distinct()];
        }

        /// <summary>
        /// Returns what tells two entries apart: the rule, for a link also the relation and the
        /// direction it follows, for a group the column.
        /// </summary>
        /// <param name="settings">The entry.</param>
        /// <returns>The signature.</returns>
        private static string Signature(HierarchyPathRule settings)
        {
            if (settings.IsGroup)
            {
                return $"{HierarchyPathRule.GroupKey}|{settings.Field}";
            }

            var types = string.Join(",", (settings.RelationTypes ?? []).Select(x => x?.Trim().ToLowerInvariant()).Order());

            return $"{settings.Key?.Trim()}|{types}|{(settings.IsIncoming ? HierarchyPathRule.Incoming : HierarchyPathRule.Outgoing)}";
        }

        /// <summary>
        /// Returns whether an entry stands alone in its level: a grouping, or a rule placing no
        /// objects (the class structure, the inheritance). An unknown rule is refused on its own.
        /// </summary>
        /// <param name="settings">The entry.</param>
        /// <returns>True if no other entry may share its level.</returns>
        public static bool StandsAlone(HierarchyPathRule settings)
        {
            return settings.IsGroup || CoreHub.HierarchyRuleManager.Get(settings.Key) is { YieldsObjects: false };
        }

        /// <summary>
        /// Checks the levels of a folder and collects why they are refused.
        /// </summary>
        /// <param name="levels">The levels.</param>
        /// <param name="relationTypeExists">Answers whether a relation type exists.</param>
        /// <param name="errors">Collects the internationalization keys of the reasons.</param>
        private static void ValidateLevels(IReadOnlyList<HierarchyPathLevel> levels, Func<string, bool> relationTypeExists, List<string> errors)
        {
            if (levels.Count == 0)
            {
                errors.Add("kleenestar.core:hierarchypath.error.nolevel");

                return;
            }

            if (levels.Count > MaxLevels)
            {
                errors.Add("kleenestar.core:hierarchypath.error.levels");
            }

            // the root offers both kinds of row; after that, a level's rows are what its rules yield
            var aboveYieldsClasses = true;
            // the columns the objects of the level above already stand grouped by
            var enclosing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            // the entries the last level with rules unfolded to all depths: the same entry in a
            // level below finds nothing more
            var exhausted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var level in levels)
            {
                var rules = (level?.Rules ?? []).Where(x => x is not null).ToList();

                if (rules.Count == 0)
                {
                    errors.Add("kleenestar.core:hierarchypath.error.norule");

                    continue;
                }

                if (rules.Count > MaxRules)
                {
                    errors.Add("kleenestar.core:hierarchypath.error.rules");
                }

                var yieldsClasses = false;
                var yieldsObjects = false;
                var entries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var unfolded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var fields = new List<string>();

                foreach (var settings in rules)
                {
                    // the same entry twice in a level adds nothing
                    if (!entries.Add(Signature(settings)))
                    {
                        errors.Add("kleenestar.core:hierarchypath.error.duplicate");
                    }

                    // a grouping arranges the objects of its level and needs a column to do so
                    if (settings.IsGroup)
                    {
                        if (string.IsNullOrWhiteSpace(settings.Field))
                        {
                            errors.Add("kleenestar.core:hierarchypath.error.groupfield");
                        }
                        else
                        {
                            fields.Add(settings.Field);
                        }

                        continue;
                    }

                    var rule = CoreHub.HierarchyRuleManager.Get(settings.Key);

                    if (rule is null)
                    {
                        errors.Add("kleenestar.core:hierarchypath.error.unknownrule");

                        continue;
                    }

                    // a rule between classes finds nothing below a level of objects
                    if (!aboveYieldsClasses && !rule.AppliesBelowObjects)
                    {
                        errors.Add("kleenestar.core:hierarchypath.error.belowobjects");
                    }

                    if (exhausted.Contains(Signature(settings)))
                    {
                        errors.Add("kleenestar.core:hierarchypath.error.exhausted");
                    }

                    if (rule.FollowsLinks && (settings.RelationTypes ?? []).Any(x => !relationTypeExists(x)))
                    {
                        errors.Add("kleenestar.core:hierarchypath.error.relationtype");
                    }

                    if (settings.Recursive)
                    {
                        unfolded.Add(Signature(settings));
                    }

                    yieldsClasses |= rule.YieldsClasses;
                    yieldsObjects |= rule.YieldsObjects;
                }

                // an entry that places no objects - a grouping, the class structure, the
                // inheritance - stands alone in its level; only entries placing objects (links,
                // sub-objects) share one. A second grouping subdivides in a level below
                if (rules.Count > 1 && rules.Any(StandsAlone))
                {
                    errors.Add("kleenestar.core:hierarchypath.error.alone");
                }

                var groupsOnly = fields.Count > 0 && rules.All(x => x.IsGroup);

                if (groupsOnly)
                {
                    // a level of groups alone below objects subdivides the groups they stand in;
                    // grouping them again by one of those columns makes a single group each
                    if (!aboveYieldsClasses && fields.Any(enclosing.Contains))
                    {
                        errors.Add("kleenestar.core:hierarchypath.error.regroup");
                    }

                    if (aboveYieldsClasses)
                    {
                        enclosing.Clear();
                    }

                    enclosing.UnionWith(fields);
                    yieldsClasses = false;
                }
                else
                {
                    // the level places new rows, grouped by its own columns only
                    enclosing = new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
                    exhausted = unfolded;
                }

                aboveYieldsClasses = yieldsClasses;
            }
        }

        /// <summary>
        /// Returns the record the edit dialog of a path loads.
        /// </summary>
        /// <param name="path">The path.</param>
        /// <returns>The record.</returns>
        public static object Read(HierarchyPath path)
        {
            return new
            {
                id = path.Id,
                name = path.Name,
                levels = HierarchyPathDefinition.Parse(path.Levels).ToJson(),
                // the multi-select reads its value as the ids joined the way it submits them
                sharedWith = string.Join(";", path.SharedWith ?? [])
            };
        }
    }
}
