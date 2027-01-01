using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebPermission;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Threading;
using WebExpress.WebApp.WebIndex;
using WebExpress.WebCore;
using WebExpress.WebIndex.Queries;
using WebExpress.WebIndex.Wql;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebQuickfilter
{
    /// <summary>
    /// Makes the fields of the classes WQL attributes of an object, so a statement filters by
    /// them as by a property: <c>Priority = "High"</c>, <c>Estimate &gt; 3</c>,
    /// <c>StoryPoints is null</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// An attribute stands for every field of its name: an object is compared by the field of
    /// that name its own class defines. The name is the field's name without blanks and
    /// punctuation (<c>Story Points</c> is written <c>StoryPoints</c>); a name a property of the
    /// object or a keyword of WQL carries is left out, as is a field whose values cannot be
    /// compared (attachments, passwords, avatars, cascading references). Numbers, dates and
    /// truth values compare as such, every other field as its text, an editor document as its
    /// words. A reference compares as the summaries of the objects it names
    /// (<c>StorageLocation = "Shelf 1"</c>), only of those the reader may read; a reference to
    /// several objects meets a condition when one of them does.
    /// </para>
    /// <para>
    /// The values live in rows of their own, which neither a query of the store nor the object
    /// in memory reaches. The attributes therefore resolve their conditions themselves
    /// (<see cref="IWqlResolvedAttribute{TIndexItem}"/>): a condition is evaluated against the
    /// stored values of its fields when the statement is built, and the set of the objects
    /// that meet it takes its place, so the statement runs in memory and in the store alike.
    /// The sets hold object ids only; what an object reveals is still decided by the reads
    /// that the statement narrows. What is not resolved (an ordering by a field, a field
    /// compared with another attribute) reads the value per object.
    /// </para>
    /// <para>
    /// The index manager hands the attributes of every field to every parser over objects it
    /// creates (<see cref="Register"/>); the WQL prompts over objects offer only the fields
    /// the view forms of their classes show.
    /// </para>
    /// </remarks>
    public static partial class ObjectFieldAttributes
    {
        /// <summary>
        /// The words of WQL a field must not be named like, since a statement would read them
        /// as the keyword.
        /// </summary>
        private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
        {
            "and", "or", "not", "order", "by", "asc", "desc", "take", "skip", "in", "is", "between",
            "null", "true", "false", "like", "contains", "starts", "ends", "with", "empty", WqlWithin.Name,
            "approvalPending", "approvalAwaitingMe", "approvalOverdue", "approvalApproved", "approvalRejected", "approvalCancelled",
            "hasSla", "slaBreached", "slaAtRisk", "slaPaused", "slaMet",
            WqlRelation.LinkedTo, WqlRelation.HasLink, WqlRelation.LinkedWith, WqlRelation.LinkedChain,
            WqlFulltext.Name, WqlLabel.Name, WqlState.Open, WqlState.Done
        };

        /// <summary>
        /// How long the attributes of the fields are reused while no field was written in this
        /// process; another replica writes fields without advancing the local version.
        /// </summary>
        private static readonly TimeSpan CacheLifetime = TimeSpan.FromSeconds(30);

        private static readonly Func<IEnumerable<IWqlAttribute<ObjectEntity>>> Source = All;
        private static readonly Lock Sync = new();
        private static (long Version, DateTime Read, IReadOnlyList<IWqlAttribute<ObjectEntity>> Attributes) _cache;

        /// <summary>
        /// Registers the fields with the index manager of the host, so every parser over
        /// objects it creates knows them. Without a host nothing is registered.
        /// </summary>
        public static void Register()
        {
            WebEx.ComponentHub?.GetComponentManager<IndexManager>()?.RegisterWqlAttributes(Source);
        }

        /// <summary>
        /// Returns the name a statement writes for a field: its name without blanks and
        /// punctuation, led by an underscore when it would start with a digit.
        /// </summary>
        /// <param name="fieldName">The name of the field.</param>
        /// <returns>The name, or null when nothing writable is left or the name is taken.</returns>
        public static string NameOf(string fieldName)
        {
            var name = new string([.. (fieldName ?? "").Where(x => char.IsLetterOrDigit(x) || x == '_')]);

            if (name.Length == 0)
            {
                return null;
            }

            if (char.IsDigit(name[0]))
            {
                name = "_" + name;
            }

            return Reserved.Contains(name) || IsProperty(name) ? null : name;
        }

        /// <summary>
        /// Returns whether a field can be named in a statement: an active field of a type whose
        /// values compare, with a name a statement can write.
        /// </summary>
        /// <param name="field">The field.</param>
        /// <returns>True if the field can be named.</returns>
        public static bool IsQueryable(Field field)
        {
            return field is not null && !field.Deprecated && field.State == FieldState.Active
                && KindOf(field.FieldType) is not null && NameOf(field.Name) is not null;
        }

        /// <summary>
        /// Returns the attributes of every queryable field of every class, one per name.
        /// </summary>
        /// <returns>The attributes; none without a host.</returns>
        public static IEnumerable<IWqlAttribute<ObjectEntity>> All()
        {
            var version = EntityVersions.Of(typeof(Field));

            lock (Sync)
            {
                if (_cache.Attributes is not null && _cache.Version == version && DateTime.UtcNow - _cache.Read < CacheLifetime)
                {
                    return _cache.Attributes;
                }
            }

            IReadOnlyList<IWqlAttribute<ObjectEntity>> attributes;

            try
            {
                attributes = [.. Of(CoreHub.FieldManager?.GetFields(new Query<Field>()) ?? [])];
            }
            catch (InvalidOperationException)
            {
                // without a host (a test without managers) there are no fields to name
                return [];
            }

            lock (Sync)
            {
                _cache = (version, DateTime.UtcNow, attributes);
            }

            return attributes;
        }

        /// <summary>
        /// Returns the attributes of fields, one per name: a name shared by fields of different
        /// kinds compares as text.
        /// </summary>
        /// <param name="fields">The fields.</param>
        /// <returns>The attributes.</returns>
        public static IEnumerable<IWqlAttribute<ObjectEntity>> Of(IEnumerable<Field> fields)
        {
            // a path into a reference names the fields of the same set
            var catalog = new List<IWqlAttribute<ObjectEntity>>();

            foreach (var group in (fields ?? []).Where(IsQueryable).GroupBy(x => NameOf(x.Name), StringComparer.OrdinalIgnoreCase))
            {
                var ids = group.Select(x => x.Id).Distinct().ToArray();
                var kinds = group.Select(x => KindOf(x.FieldType).Value).Distinct().ToList();
                var references = group.Where(x => x.FieldType == FieldType.Reference).Select(x => x.Id).Distinct().ToArray();

                catalog.Add((kinds.Count == 1 ? kinds[0] : ValueKind.Text) switch
                {
                    ValueKind.Number => new FieldAttribute<double?>(group.Key, Reader(nameof(Number), ids), Plain(ToNumber), ids),
                    ValueKind.Date => new FieldAttribute<DateTime?>(group.Key, Reader(nameof(Date), ids), Plain(ToDate), ids),
                    ValueKind.Boolean => new FieldAttribute<bool?>(group.Key, Reader(nameof(Boolean), ids), Plain(ToBoolean), ids),
                    _ when references.Length > 0 => new ReferenceAttribute(new FieldAttribute<string>(group.Key, Reader(nameof(ReferenceText), ids, references),
                        rows => TextOf(rows, [.. references]), ids), references, catalog),
                    _ => new FieldAttribute<string>(group.Key, Reader(nameof(Text), ids), Plain(ToText), ids)
                });
            }

            return catalog;
        }

        /// <summary>
        /// Returns whether a registered attribute is the attribute of fields.
        /// </summary>
        /// <param name="attribute">The attribute.</param>
        /// <returns>True if it reads fields.</returns>
        public static bool IsField(IWqlAttribute<ObjectEntity> attribute)
        {
            return attribute is IFieldAttribute;
        }


        /// <summary>
        /// Returns the fields an attribute name stands for.
        /// </summary>
        /// <param name="name">The name as a statement writes it, in any casing.</param>
        /// <returns>The ids of the fields; empty for a name (or a path) that is no field.</returns>
        public static IReadOnlyList<Guid> FieldsOf(string name)
        {
            return All().FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)) is IFieldAttribute attribute
                ? attribute.FieldIds
                : [];
        }

        /// <summary>
        /// Returns whether an attribute name stands for references to objects.
        /// </summary>
        /// <param name="name">The name of the attribute.</param>
        /// <returns>True if one of its fields is a reference.</returns>
        public static bool IsReference(string name)
        {
            return All().Any(x => x is ReferenceAttribute && string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Returns the conversion of stored values, which need not be those the objects hold now,
        /// into the values the attribute compares as.
        /// </summary>
        /// <param name="name">The name of the attribute.</param>
        /// <param name="rows">The stored values the conversion will see.</param>
        /// <returns>The conversion; a value that compares as nothing is answered as null.</returns>
        public static Func<Value, IEnumerable<object>> Comparer(string name, IReadOnlyList<Value> rows)
        {
            return All().FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)) is IFieldAttribute attribute
                ? attribute.Comparer(rows)
                : _ => [];
        }

        /// <summary>
        /// Reads the text of a field of an object, where a statement cannot be resolved ahead.
        /// </summary>
        /// <param name="item">The object.</param>
        /// <param name="fieldIds">The fields of the attribute.</param>
        /// <returns>The text, or null when the object holds none.</returns>
        public static string Text(ObjectEntity item, Guid[] fieldIds)
        {
            return ToText(Read(item, fieldIds)?.Data);
        }

        /// <summary>
        /// Reads the text of a field of an object whose fields of the name include references,
        /// where a statement cannot be resolved ahead: a reference as the summaries of the
        /// objects it names that the reader may read, every other field as its text.
        /// </summary>
        /// <param name="item">The object.</param>
        /// <param name="fieldIds">The fields of the attribute.</param>
        /// <param name="referenceIds">The fields of the attribute that are references.</param>
        /// <returns>The text, or null when the object holds none.</returns>
        public static string ReferenceText(ObjectEntity item, Guid[] fieldIds, Guid[] referenceIds)
        {
            var value = Read(item, fieldIds);

            if (value is null)
            {
                return null;
            }

            var texts = TextOf([value], [.. referenceIds ?? []])(value).Where(x => x is not null).ToList();

            return texts.Count == 0 ? null : string.Join(", ", texts);
        }

        /// <summary>
        /// Reads the number of a field of an object, where a statement cannot be resolved ahead.
        /// </summary>
        /// <param name="item">The object.</param>
        /// <param name="fieldIds">The fields of the attribute.</param>
        /// <returns>The number, or null when the object holds none.</returns>
        public static double? Number(ObjectEntity item, Guid[] fieldIds)
        {
            return ToNumber(Read(item, fieldIds)?.Data);
        }

        /// <summary>
        /// Reads the point in time of a field of an object, where a statement cannot be
        /// resolved ahead.
        /// </summary>
        /// <param name="item">The object.</param>
        /// <param name="fieldIds">The fields of the attribute.</param>
        /// <returns>The point in time, or null when the object holds none.</returns>
        public static DateTime? Date(ObjectEntity item, Guid[] fieldIds)
        {
            return ToDate(Read(item, fieldIds)?.Data);
        }

        /// <summary>
        /// Reads the truth value of a field of an object, where a statement cannot be resolved
        /// ahead.
        /// </summary>
        /// <param name="item">The object.</param>
        /// <param name="fieldIds">The fields of the attribute.</param>
        /// <returns>The truth value, or null when the object holds none.</returns>
        public static bool? Boolean(ObjectEntity item, Guid[] fieldIds)
        {
            return ToBoolean(Read(item, fieldIds)?.Data);
        }

        /// <summary>
        /// Converts a stored value into the text it compares as: an editor document as its
        /// words, a blank value as none.
        /// </summary>
        /// <param name="data">The stored value.</param>
        /// <returns>The text, or null.</returns>
        public static string ToText(string data)
        {
            return string.IsNullOrWhiteSpace(data) ? null : ProseText.ToPlainText(data);
        }

        /// <summary>
        /// Converts a stored value into the number it compares as.
        /// </summary>
        /// <param name="data">The stored value.</param>
        /// <returns>The number, or null when the value is none.</returns>
        public static double? ToNumber(string data)
        {
            return double.TryParse(data, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : null;
        }

        /// <summary>
        /// Converts a stored value into the point in time it compares as.
        /// </summary>
        /// <param name="data">The stored value.</param>
        /// <returns>The point in time, or null when the value is none.</returns>
        public static DateTime? ToDate(string data)
        {
            return DateTime.TryParse(data, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var date) ? date : null;
        }

        /// <summary>
        /// Converts a stored value into the truth value it compares as.
        /// </summary>
        /// <param name="data">The stored value.</param>
        /// <returns>The truth value, or null when the value is none.</returns>
        public static bool? ToBoolean(string data)
        {
            return bool.TryParse(data?.Trim(), out var value) ? value : null;
        }

        /// <summary>
        /// Splits a stored reference into the ids of the objects it names.
        /// </summary>
        /// <param name="data">The stored value.</param>
        /// <returns>The ids, or null when the value is no reference (a legacy text).</returns>
        public static IReadOnlyList<Guid> ReferencedIds(string data)
        {
            var parts = (data ?? "").Split([';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var ids = new List<Guid>(parts.Length);

            foreach (var part in parts)
            {
                if (!Guid.TryParse(part, out var id))
                {
                    return null;
                }

                ids.Add(id);
            }

            return ids;
        }

        /// <summary>
        /// Returns the summaries of the objects the reader may read, read at once.
        /// </summary>
        /// <param name="ids">The ids of the objects.</param>
        /// <returns>The summaries by id; an object without summary is left out.</returns>
        public static IReadOnlyDictionary<Guid, string> Summaries(IEnumerable<Guid> ids)
        {
            var wanted = (ids ?? []).Distinct().ToList();

            if (wanted.Count == 0)
            {
                return new Dictionary<Guid, string>();
            }

            return CoreHub.ObjectManager
                .GetObjects(ContentVisibility.Restrict(new Query<ObjectEntity>().Where(x => wanted.Contains(x.Id))))
                .Where(x => !string.IsNullOrWhiteSpace(x.Summary))
                .ToDictionary(x => x.Id, x => x.Summary);
        }

        /// <summary>
        /// Returns the conversion of a stored value into the one value it compares as.
        /// </summary>
        /// <typeparam name="TValue">The type the values compare as.</typeparam>
        /// <param name="convert">The conversion of a stored value.</param>
        /// <returns>The conversion of the rows of a statement.</returns>
        private static Func<IReadOnlyList<Value>, Func<Value, IEnumerable<TValue>>> Plain<TValue>(Func<string, TValue> convert)
        {
            return _ => value => [convert(value.Data)];
        }

        /// <summary>
        /// Returns the conversion of the stored values of fields that include references into
        /// the texts they compare as; the summaries of every object the rows name are read
        /// at once.
        /// </summary>
        /// <param name="rows">The stored values the conversion will see.</param>
        /// <param name="referenceIds">The fields that are references.</param>
        /// <returns>The conversion: a reference to the summaries of the readable objects it
        /// names (none when it names no readable one), a legacy text and every other field to
        /// its text.</returns>
        private static Func<Value, IEnumerable<string>> TextOf(IReadOnlyList<Value> rows, HashSet<Guid> referenceIds)
        {
            var targets = rows
                .Where(x => referenceIds.Contains(x.FieldId))
                .SelectMany(x => ReferencedIds(x.Data) ?? [])
                .ToList();
            var summaries = Summaries(targets);

            return value =>
            {
                var ids = referenceIds.Contains(value.FieldId) ? ReferencedIds(value.Data) : null;

                return ids is null
                    ? [ToText(value.Data)]
                    : [.. ids.Where(summaries.ContainsKey).Select(x => summaries[x])];
            };
        }

        /// <summary>
        /// Returns the builder of the call of a reader of <see cref="ObjectFieldAttributes"/>
        /// that reads the value of an object.
        /// </summary>
        /// <param name="reader">The name of the reader.</param>
        /// <param name="arguments">The arguments after the object.</param>
        /// <returns>The builder of the call.</returns>
        private static Func<ParameterExpression, Expression> Reader(string reader, params Guid[][] arguments)
        {
            var method = typeof(ObjectFieldAttributes).GetMethod(reader);

            return item => Expression.Call(method, [item, .. arguments.Select(x => Expression.Constant(x))]);
        }

        /// <summary>
        /// Returns the kind a field type compares as, or null for a type whose values do not
        /// compare.
        /// </summary>
        /// <param name="type">The field type.</param>
        /// <returns>The kind, or null.</returns>
        private static ValueKind? KindOf(FieldType type)
        {
            return type switch
            {
                FieldType.Attachment or FieldType.Password or FieldType.Avatar or FieldType.CascadingReference => null,
                FieldType.Number or FieldType.Rating or FieldType.Slider or FieldType.Estimate => ValueKind.Number,
                FieldType.Date => ValueKind.Date,
                FieldType.Boolean => ValueKind.Boolean,
                _ => ValueKind.Text
            };
        }

        /// <summary>
        /// Returns whether a property of the object, which a statement reaches first, carries a
        /// name.
        /// </summary>
        /// <param name="name">The name.</param>
        /// <returns>True if a property carries it.</returns>
        private static bool IsProperty(string name)
        {
            return WqlPropertyMembers.Of(typeof(ObjectEntity)).Any(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Reads the stored value of the first of the fields an object holds one for.
        /// </summary>
        /// <param name="item">The object.</param>
        /// <param name="fieldIds">The fields.</param>
        /// <returns>The stored value, or null.</returns>
        private static Value Read(ObjectEntity item, Guid[] fieldIds)
        {
            if (item is null || fieldIds is null)
            {
                return null;
            }

            foreach (var fieldId in fieldIds)
            {
                var value = CoreHub.ValueManager.GetValue(item.Id, fieldId);

                if (!string.IsNullOrWhiteSpace(value?.Data))
                {
                    return value;
                }
            }

            return null;
        }

        /// <summary>
        /// The kinds a stored value compares as.
        /// </summary>
        private enum ValueKind
        {
            /// <summary>The value compares as its text.</summary>
            Text,

            /// <summary>The value compares as a number.</summary>
            Number,

            /// <summary>The value compares as a point in time.</summary>
            Date,

            /// <summary>The value compares as a truth value.</summary>
            Boolean
        }

        /// <summary>
        /// Marks the attributes of fields.
        /// </summary>
        private interface IFieldAttribute
        {
            /// <summary>
            /// Gets the fields of the name.
            /// </summary>
            IReadOnlyList<Guid> FieldIds { get; }

            /// <summary>
            /// Returns the conversion of stored values into the values they compare as.
            /// </summary>
            /// <param name="rows">The stored values the conversion will see.</param>
            /// <returns>The conversion.</returns>
            Func<Value, IEnumerable<object>> Comparer(IReadOnlyList<Value> rows);
        }

        /// <summary>
        /// The attribute of the fields of one name.
        /// </summary>
        /// <typeparam name="TValue">The type the values compare as.</typeparam>
        /// <param name="name">The name a statement writes.</param>
        /// <param name="reader">The builder of the call that reads the value of an object.</param>
        /// <param name="convert">The conversion of the stored values a condition is evaluated
        /// against: given every row, it answers the values one row compares as (a reference
        /// to several objects compares as several).</param>
        /// <param name="fieldIds">The fields of the name.</param>
        private sealed class FieldAttribute<TValue>(string name, Func<ParameterExpression, Expression> reader,
            Func<IReadOnlyList<Value>, Func<Value, IEnumerable<TValue>>> convert, Guid[] fieldIds)
            : IWqlResolvedAttribute<ObjectEntity>, IFieldAttribute, IObjectValues
        {
            /// <summary>
            /// Gets the fields of the name.
            /// </summary>
            public IReadOnlyList<Guid> FieldIds => fieldIds;

            /// <summary>
            /// Returns the conversion of stored values into the values they compare as.
            /// </summary>
            /// <param name="rows">The stored values the conversion will see.</param>
            /// <returns>The conversion.</returns>
            public Func<Value, IEnumerable<object>> Comparer(IReadOnlyList<Value> rows)
            {
                var values = convert(rows);

                return row => values(row).Cast<object>();
            }

            /// <summary>
            /// Returns the values objects hold for the fields, each as the values it compares
            /// as (a reference to several objects as several).
            /// </summary>
            /// <param name="objectIds">The objects.</param>
            /// <returns>The values by object; an object without a value is absent.</returns>
            public IReadOnlyDictionary<Guid, IReadOnlyList<object>> ValuesOf(IReadOnlyCollection<Guid> objectIds)
            {
                var ids = fieldIds.ToList();
                var objects = objectIds.Distinct().ToList();

                if (objects.Count == 0)
                {
                    return new Dictionary<Guid, IReadOnlyList<object>>();
                }

                var rows = CoreHub.ValueManager
                    .GetValues(new Query<Value>().Where(x => ids.Contains(x.FieldId) && objects.Contains(x.ObjectId) && x.Data != null && x.Data != ""))
                    .GroupBy(x => x.ObjectId)
                    .Select(x => x.First())
                    .ToList();
                var values = convert(rows);

                return rows.ToDictionary(x => x.ObjectId, x => (IReadOnlyList<object>)[.. values(x).Where(v => v is not null).Cast<object>()]);
            }

            private static readonly MethodInfo ContainsMethod = typeof(Enumerable).GetMethods()
                .First(x => x.Name == nameof(Enumerable.Contains) && x.GetParameters().Length == 2)
                .MakeGenericMethod(typeof(Guid));

            /// <summary>
            /// Returns the name a statement writes.
            /// </summary>
            public string Name { get; } = name;

            /// <summary>
            /// Returns the type the values compare as.
            /// </summary>
            public Type Type => typeof(TValue);

            /// <summary>
            /// Builds the expression that reads the value of an object, once per object.
            /// </summary>
            /// <param name="item">The parameter of the object.</param>
            /// <returns>The call of the reader.</returns>
            public Expression ToExpression(ParameterExpression item)
            {
                return reader(item);
            }

            /// <summary>
            /// Evaluates a condition against the stored values of the fields and answers the
            /// membership in the objects that meet it. An object without a value meets the
            /// condition as the value none does, as does a value that compares as nothing (a
            /// reference to no readable object); one that compares as several values meets it
            /// when one of them does.
            /// </summary>
            /// <param name="item">The parameter of the object.</param>
            /// <param name="condition">The condition as a test of the value.</param>
            /// <returns>The membership test.</returns>
            public Expression Resolve(ParameterExpression item, LambdaExpression condition)
            {
                var test = (Func<TValue, bool>)condition.Compile();

                bool Meets(TValue value)
                {
                    try
                    {
                        return test(value);
                    }
                    catch (Exception ex) when (ex is NullReferenceException or InvalidOperationException or FormatException)
                    {
                        return false;
                    }
                }

                var ids = fieldIds.ToList();
                var none = Meets(default);
                var rows = CoreHub.ValueManager
                    .GetValues(new Query<Value>().Where(x => ids.Contains(x.FieldId) && x.Data != null && x.Data != ""))
                    .ToList();
                var values = convert(rows);

                bool MeetsAny(Value row)
                {
                    var compared = values(row).ToList();

                    return compared.Count == 0 ? none : compared.Any(Meets);
                }

                var set = rows
                    .GroupBy(x => x.ObjectId)
                    .Where(x => MeetsAny(x.First()) != none)
                    .Select(x => x.Key)
                    .ToHashSet();

                // held by an object, so a store receives the ids as a parameter
                var contains = Expression.Call(ContainsMethod, Expression.Property(Expression.Constant(new IdSet(set)), nameof(IdSet.Ids)),
                    Expression.Property(item, nameof(ObjectEntity.Id)));

                return none ? Expression.Not(contains) : contains;
            }
        }

        /// <summary>
        /// Holds the ids of a resolved condition.
        /// </summary>
        /// <param name="ids">The ids.</param>
        private sealed class IdSet(HashSet<Guid> ids)
        {
            /// <summary>
            /// Returns the ids.
            /// </summary>
            public HashSet<Guid> Ids { get; } = ids;
        }
    }
}
