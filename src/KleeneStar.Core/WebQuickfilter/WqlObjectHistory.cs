using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebPermission;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebIndex;
using WebExpress.WebCore;
using WebExpress.WebIndex.Queries;
using WebExpress.WebIndex.Wql.History;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebQuickfilter
{
    /// <summary>
    /// Answers the WQL conditions on former values of an object from its commit chain:
    /// <c>Assignee was "Max"</c>, <c>State changed after "2026-01-01"</c>,
    /// <c>Priority was in ("High", "Critical") by currentUser()</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The chain records every change of a class field and of the system properties
    /// (<see cref="ObjectProperty"/>). A value is held from the change that set it to the next
    /// one, so a period finds the objects that held it within, not only those it was set in. The
    /// value an object holds now counts as well. An object without a recorded change of the
    /// attribute has held its current value since its creation, by nobody.
    /// </para>
    /// <para>
    /// References are recorded as ids and compared by the names they carry now: an account that
    /// was renamed is found by its new name, a deleted one no longer. An object the reader may
    /// not read, and one that is gone, is no value, as in a condition on the current one, and the objects whose history
    /// the reader may not read (<c>object_read_history</c>) are left out of the answer.
    /// </para>
    /// <para>
    /// This is the history of the objects; <see cref="WqlHistoryManager"/> keeps the queries an
    /// account has run.
    /// </para>
    /// </remarks>
    public sealed class WqlObjectHistory : IWqlHistoryProvider<ObjectEntity>
    {
        /// <summary>
        /// The recorded system properties by the names a statement writes them.
        /// </summary>
        private static readonly Dictionary<string, Property> Properties = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Summary"] = new(ObjectProperty.Summary, Texts, () => ModelHub.GetPropertyStates(x => x.Summary, x => x)),
            ["State"] = new(ObjectProperty.State, States, () => ModelHub.GetPropertyStates(x => x.State, x => x.ToString())),
            ["Assignee"] = new(ObjectProperty.Assignee, Accounts, Assignees, AccountIds),
            ["Assignee.Name"] = new(ObjectProperty.Assignee, Accounts, Assignees, AccountIds),
            ["Parent"] = new(ObjectProperty.Parent, raws => Objects(raws, x => x.Summary), Parents),
            ["Parent.Summary"] = new(ObjectProperty.Parent, raws => Objects(raws, x => x.Summary), Parents),
            ["Parent.Key"] = new(ObjectProperty.Parent, raws => Objects(raws, x => x.Key), Parents),
            ["SecurityLevel"] = new(ObjectProperty.SecurityLevel, SecurityLevels, Levels),
            ["SecurityLevel.Name"] = new(ObjectProperty.SecurityLevel, SecurityLevels, Levels)
        };

        /// <summary>
        /// Gets the provider.
        /// </summary>
        public static WqlObjectHistory Provider { get; } = new();

        /// <summary>
        /// Registers the provider with the index manager of the host, so every parser over objects
        /// it creates knows it. Without a host nothing is registered.
        /// </summary>
        public static void Register()
        {
            WebEx.ComponentHub?.GetComponentManager<IndexManager>()?.RegisterWqlHistory(Provider);
        }

        /// <summary>
        /// Returns whether the history of an attribute is recorded.
        /// </summary>
        /// <param name="attribute">The name of the attribute.</param>
        /// <returns>True for a recorded system property and a field that can be compared.</returns>
        public bool Supports(string attribute)
        {
            return !string.IsNullOrWhiteSpace(attribute)
                && (Properties.ContainsKey(attribute) || ObjectFieldAttributes.FieldsOf(attribute).Count > 0);
        }

        /// <summary>
        /// Finds the objects whose history meets a condition.
        /// </summary>
        /// <param name="query">What is asked of the history.</param>
        /// <returns>The ids of the objects.</returns>
        public IEnumerable<Guid> Find(WqlHistoryQuery query)
        {
            ArgumentNullException.ThrowIfNull(query);

            Properties.TryGetValue(query.Attribute, out var property);

            var fieldIds = property is null ? ObjectFieldAttributes.FieldsOf(query.Attribute) : [];

            return WithReadableHistory(query.IsChange
                ? Changed(query, property, ModelHub.GetAttributeChanges(property?.Name, fieldIds))
                : Held(query, property, fieldIds));
        }

        /// <summary>
        /// Finds the objects whose attribute was changed after their creation.
        /// </summary>
        /// <param name="query">The period and the author asked for.</param>
        /// <param name="property">The system property, or null for class fields.</param>
        /// <param name="changes">The changes of the attribute.</param>
        /// <returns>The ids of the objects.</returns>
        private static HashSet<Guid> Changed(WqlHistoryQuery query, Property property, IReadOnlyList<AttributeChange> changes)
        {
            var isAuthor = AuthorTest(query, changes);
            var differs = DifferenceTest(property, query.Attribute, changes);

            return
            [
                .. changes
                    .Where(x => !x.Initial && differs(x))
                    .Where(x => query.Contains(x.Changed) && isAuthor(x))
                    .Select(x => x.ObjectId)
            ];
        }

        /// <summary>
        /// Returns the test whether a change changed something the reader may know of: one
        /// between references to hidden objects, or between one and none, did not.
        /// </summary>
        /// <param name="property">The system property, or null for class fields.</param>
        /// <param name="attribute">The name of the attribute.</param>
        /// <param name="changes">The changes the test will see.</param>
        /// <returns>The test.</returns>
        private static Func<AttributeChange, bool> DifferenceTest(Property property, string attribute, IReadOnlyList<AttributeChange> changes)
        {
            static bool raw(AttributeChange x) => !string.Equals(x.OldValue ?? "", x.NewValue ?? "", StringComparison.Ordinal);

            if (property is null ? !ObjectFieldAttributes.IsReference(attribute) : property.Name != ObjectProperty.Parent)
            {
                return raw;
            }

            var readable = Read(changes.SelectMany(x => new[] { x.OldValue, x.NewValue }).SelectMany(x => ObjectFieldAttributes.ReferencedIds(x) ?? []), x => x.Id);

            return x => raw(x)
                && (ObjectFieldAttributes.ReferencedIds(x.OldValue) is not { } before
                    || ObjectFieldAttributes.ReferencedIds(x.NewValue) is not { } after
                    || !before.Where(readable.ContainsKey).ToHashSet().SetEquals(after.Where(readable.ContainsKey)));
        }

        /// <summary>
        /// Finds the objects whose attribute holds or held a value that meets the condition.
        /// </summary>
        /// <param name="query">The value, the period and the author asked for.</param>
        /// <param name="property">The system property, or null for class fields.</param>
        /// <param name="fieldIds">The class fields.</param>
        /// <returns>The ids of the objects.</returns>
        private static HashSet<Guid> Held(WqlHistoryQuery query, Property property, IReadOnlyList<Guid> fieldIds)
        {
            // where the recorded values that match are known ahead, the store narrows by them
            var values = query.Matches(null) ? null : property?.Candidates?.Invoke(query.Matches);
            var changes = ModelHub.GetAttributeChanges(property?.Name, fieldIds, values);
            var states = (property is null ? ModelHub.GetFieldStates(fieldIds) : property.Current()).ToLookup(x => x.ObjectId);
            var matches = ValueTest(query, property,
                changes.SelectMany(x => new[] { (x.FieldId, x.OldValue), (x.FieldId, x.NewValue) }).Concat(states.SelectMany(x => x).Select(x => (x.FieldId, x.Value))));
            var isAuthor = AuthorTest(query, changes);
            var result = new HashSet<Guid>();
            var chains = changes.GroupBy(x => x.ObjectId).ToDictionary(x => x.Key, x => x.ToList());
            // the store left out the chains that never name a value asked for
            var recorded = new Lazy<IReadOnlySet<Guid>>(() => values is null ? new HashSet<Guid>() : ModelHub.GetRecordedObjectIds(property.Name));
            var now = DateTime.UtcNow;

            foreach (var state in states)
            {
                var created = state.First().Created;

                // what no commit tells of was set by nobody known
                bool holds(DateTime since) => query.IsAuthor is null && query.Overlaps(since, null) && state.Any(x => matches(x.FieldId, x.Value));

                if (!chains.TryGetValue(state.Key, out var steps))
                {
                    if (holds(created) && (!recorded.Value.Contains(state.Key) || holds(now)))
                    {
                        result.Add(state.Key);
                    }

                    continue;
                }

                // a chain that does not begin with the creation, or names the attribute later
                // only, held the value before its first change since the object exists
                var before = !steps[0].Initial && query.IsAuthor is null
                    && created < steps[0].Changed
                    && query.Overlaps(created, steps[0].Changed)
                    && matches(steps[0].FieldId, steps[0].OldValue);

                // a value replaced without a commit (a deleted security level clears the objects
                // that carried it) is held at least now; when it was replaced nobody knows
                var stale = !state.Any(x => string.Equals(x.Value ?? "", steps[^1].NewValue ?? "", StringComparison.OrdinalIgnoreCase));

                if (before || (stale && holds(now)) || steps.Where((x, i) => query.Overlaps(x.Changed, i + 1 < steps.Count ? steps[i + 1].Changed : stale ? now : null)
                    && isAuthor(x) && matches(x.FieldId, x.NewValue)).Any())
                {
                    result.Add(state.Key);
                }
            }

            return result;
        }

        /// <summary>
        /// Returns the test of a recorded value. Every distinct value is converted and compared
        /// once, however many objects held it.
        /// </summary>
        /// <param name="query">The condition.</param>
        /// <param name="property">The system property, or null for class fields.</param>
        /// <param name="recorded">The recorded values the test will see.</param>
        /// <returns>The test of a value of a field, or of a system property without one.</returns>
        private static Func<Guid?, string, bool> ValueTest(WqlHistoryQuery query, Property property, IEnumerable<(Guid? FieldId, string Value)> recorded)
        {
            var absent = query.Matches(null);
            var distinct = recorded.Where(x => !string.IsNullOrWhiteSpace(x.Value)).Distinct().ToList();
            Func<Guid?, string, IEnumerable<object>> convert;

            if (property is not null)
            {
                var values = property.Convert([.. distinct.Select(x => x.Value).Distinct()]);

                convert = (_, value) => values.TryGetValue(value, out var converted) ? [converted] : [];
            }
            else
            {
                var rows = distinct.ConvertAll(x => new Value { FieldId = x.FieldId ?? Guid.Empty, Data = x.Value });
                var values = ObjectFieldAttributes.Comparer(query.Attribute, rows);

                convert = (fieldId, value) => values(new Value { FieldId = fieldId ?? Guid.Empty, Data = value });
            }

            // a reference to nothing the reader may read, or to nothing that is left, is no value:
            // telling it from one would tell of the hidden object
            var met = distinct
                .Where(x => convert(x.FieldId, x.Value).Where(value => value is not null).ToList() is { Count: > 0 } found ? found.Any(query.Matches) : absent)
                .ToHashSet();

            return (fieldId, value) => string.IsNullOrWhiteSpace(value) ? absent : met.Contains((fieldId, value));
        }

        /// <summary>
        /// Returns the test of the author of a change, by the name the account carries now, else
        /// by the one recorded with the change.
        /// </summary>
        /// <param name="query">The condition.</param>
        /// <param name="changes">The changes the test will see.</param>
        /// <returns>The test; without an author asked for every change passes.</returns>
        private static Func<AttributeChange, bool> AuthorTest(WqlHistoryQuery query, IReadOnlyList<AttributeChange> changes)
        {
            if (query.IsAuthor is null)
            {
                return _ => true;
            }

            var names = CoreHub.IdentityManager.GetIdentities(new Query<Identity>()).ToDictionary(x => x.Id, x => x.Name);
            var authors = changes
                .Select(x => (x.AuthorId, x.AuthorName))
                .Distinct()
                .Where(x => query.IsAuthor(x.AuthorId is { } id && names.TryGetValue(id, out var name) ? name : x.AuthorName))
                .ToHashSet();

            return x => authors.Contains((x.AuthorId, x.AuthorName));
        }

        /// <summary>
        /// Leaves out the objects whose history the reader may not read.
        /// </summary>
        /// <param name="ids">The ids of the objects.</param>
        /// <returns>The ids of the others.</returns>
        private static HashSet<Guid> WithReadableHistory(HashSet<Guid> ids)
        {
            var refused = ContentVisibility.ClassesWithoutHistory().ToList();

            if (refused.Count > 0 && ids.Count > 0)
            {
                ids.ExceptWith(ModelHub.GetObjectIds(new Query<ObjectEntity>().Where(x => refused.Contains(x.ClassId))));
            }

            return ids;
        }

        /// <summary>
        /// Converts recorded texts, which compare as they are.
        /// </summary>
        /// <param name="raws">The recorded values.</param>
        /// <returns>The values by their recorded form.</returns>
        private static Dictionary<string, object> Texts(IReadOnlyCollection<string> raws)
        {
            return raws.ToDictionary(x => x, x => (object)x);
        }

        /// <summary>
        /// Converts recorded lifecycle states.
        /// </summary>
        /// <param name="raws">The recorded values.</param>
        /// <returns>The states by their recorded form.</returns>
        private static Dictionary<string, object> States(IReadOnlyCollection<string> raws)
        {
            return raws
                .Where(x => Enum.TryParse<WorkspaceState>(x, true, out _))
                .ToDictionary(x => x, x => (object)Enum.Parse<WorkspaceState>(x, true));
        }

        /// <summary>
        /// Converts recorded accounts into the names they carry now.
        /// </summary>
        /// <param name="raws">The recorded ids.</param>
        /// <returns>The names by the recorded id; a deleted account is absent.</returns>
        private static Dictionary<string, object> Accounts(IReadOnlyCollection<string> raws)
        {
            return Names(raws, CoreHub.IdentityManager.GetIdentities(new Query<Identity>()).ToDictionary(x => x.Id, x => x.Name));
        }

        /// <summary>
        /// Converts recorded security levels into the names they carry now.
        /// </summary>
        /// <param name="raws">The recorded ids.</param>
        /// <returns>The names by the recorded id; a deleted level is absent.</returns>
        private static Dictionary<string, object> SecurityLevels(IReadOnlyCollection<string> raws)
        {
            return Names(raws, CoreHub.SecurityLevelManager.GetSecurityLevels(new Query<Model.Entities.SecurityLevel>()).ToDictionary(x => x.Id, x => x.Name));
        }

        /// <summary>
        /// Converts recorded objects into a text of theirs, only those the reader may read.
        /// </summary>
        /// <param name="raws">The recorded ids.</param>
        /// <param name="text">The text an object compares as.</param>
        /// <returns>The texts by the recorded id.</returns>
        private static Dictionary<string, object> Objects(IReadOnlyCollection<string> raws, Func<ObjectEntity, string> text)
        {
            return Names(raws, Read(raws.Select(ParseId), text));
        }

        /// <summary>
        /// Reads something of the objects of the supplied ids the reader may read.
        /// </summary>
        /// <typeparam name="TResult">The type of what is read.</typeparam>
        /// <param name="ids">The ids.</param>
        /// <param name="read">Reads it of an object.</param>
        /// <returns>What was read by id; an unreadable or deleted object is absent.</returns>
        private static Dictionary<Guid, TResult> Read<TResult>(IEnumerable<Guid> ids, Func<ObjectEntity, TResult> read)
        {
            var result = new Dictionary<Guid, TResult>();

            // chunked for the parameter limit of SQL Server
            foreach (var chunk in ids.Where(x => x != Guid.Empty).Distinct().Chunk(500))
            {
                foreach (var item in CoreHub.ObjectManager.GetObjects(new Query<ObjectEntity>().Where(x => chunk.Contains(x.Id))))
                {
                    result[item.Id] = read(item);
                }
            }

            return result;
        }

        /// <summary>
        /// Puts names in place of recorded ids.
        /// </summary>
        /// <param name="raws">The recorded ids.</param>
        /// <param name="names">The names by id.</param>
        /// <returns>The names by the recorded id; an id without a name is absent.</returns>
        private static Dictionary<string, object> Names(IReadOnlyCollection<string> raws, Dictionary<Guid, string> names)
        {
            return raws
                .Where(x => names.GetValueOrDefault(ParseId(x)) is not null)
                .ToDictionary(x => x, x => (object)names[ParseId(x)]);
        }

        /// <summary>
        /// Returns the recorded ids of the accounts whose name meets a test.
        /// </summary>
        /// <param name="matches">The test.</param>
        /// <returns>The ids in the form the history records them.</returns>
        private static IReadOnlyCollection<string> AccountIds(Func<object, bool> matches)
        {
            return [.. CoreHub.IdentityManager.GetIdentities(new Query<Identity>()).Where(x => matches(x.Name)).Select(x => x.Id.ToString())];
        }

        /// <summary>
        /// Reads the current assignees.
        /// </summary>
        /// <returns>The values.</returns>
        private static IReadOnlyList<AttributeState> Assignees()
        {
            return ModelHub.GetPropertyStates(x => x.AssigneeId, x => x?.ToString());
        }

        /// <summary>
        /// Reads the current parents.
        /// </summary>
        /// <returns>The values.</returns>
        private static IReadOnlyList<AttributeState> Parents()
        {
            return ModelHub.GetPropertyStates(x => x.ParentId, x => x?.ToString());
        }

        /// <summary>
        /// Reads the current security levels.
        /// </summary>
        /// <returns>The values.</returns>
        private static IReadOnlyList<AttributeState> Levels()
        {
            return ModelHub.GetPropertyStates(x => x.SecurityLevelId, x => x?.ToString());
        }

        /// <summary>
        /// Parses a recorded id.
        /// </summary>
        /// <param name="value">The recorded value.</param>
        /// <returns>The id, or <see cref="Guid.Empty"/> for anything else.</returns>
        private static Guid ParseId(string value)
        {
            return Guid.TryParse(value, out var id) ? id : Guid.Empty;
        }

        /// <summary>
        /// How a system property is read from the history.
        /// </summary>
        /// <param name="Name">The name it is recorded under.</param>
        /// <param name="Convert">Converts recorded values into what they compare as.</param>
        /// <param name="Current">Reads what the objects hold now.</param>
        /// <param name="Candidates">Returns the recorded values that meet a test, or null where
        /// they are not known ahead.</param>
        private sealed record Property(string Name, Func<IReadOnlyCollection<string>, Dictionary<string, object>> Convert,
            Func<IReadOnlyList<AttributeState>> Current, Func<Func<object, bool>, IReadOnlyCollection<string>> Candidates = null);
    }
}
