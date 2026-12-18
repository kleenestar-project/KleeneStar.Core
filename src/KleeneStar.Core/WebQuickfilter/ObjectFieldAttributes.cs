using KleeneStar.Core.WebControl;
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
    /// words.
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
    public static class ObjectFieldAttributes
    {
        /// <summary>
        /// The words of WQL a field must not be named like, since a statement would read them
        /// as the keyword.
        /// </summary>
        private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
        {
            "and", "or", "not", "order", "by", "asc", "desc", "take", "skip", "in", "is", "between",
            "null", "true", "false", "like", "contains", "starts", "ends", "with", "empty", WqlWithin.Name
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
            foreach (var group in (fields ?? []).Where(IsQueryable).GroupBy(x => NameOf(x.Name), StringComparer.OrdinalIgnoreCase))
            {
                var ids = group.Select(x => x.Id).Distinct().ToArray();
                var kinds = group.Select(x => KindOf(x.FieldType).Value).Distinct().ToList();

                yield return (kinds.Count == 1 ? kinds[0] : ValueKind.Text) switch
                {
                    ValueKind.Number => new FieldAttribute<double?>(group.Key, nameof(Number), ToNumber, ids),
                    ValueKind.Date => new FieldAttribute<DateTime?>(group.Key, nameof(Date), ToDate, ids),
                    ValueKind.Boolean => new FieldAttribute<bool?>(group.Key, nameof(Boolean), ToBoolean, ids),
                    _ => new FieldAttribute<string>(group.Key, nameof(Text), ToText, ids)
                };
            }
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
        /// Reads the text of a field of an object, where a statement cannot be resolved ahead.
        /// </summary>
        /// <param name="item">The object.</param>
        /// <param name="fieldIds">The fields of the attribute.</param>
        /// <returns>The text, or null when the object holds none.</returns>
        public static string Text(ObjectEntity item, Guid[] fieldIds)
        {
            return ToText(Read(item, fieldIds));
        }

        /// <summary>
        /// Reads the number of a field of an object, where a statement cannot be resolved ahead.
        /// </summary>
        /// <param name="item">The object.</param>
        /// <param name="fieldIds">The fields of the attribute.</param>
        /// <returns>The number, or null when the object holds none.</returns>
        public static double? Number(ObjectEntity item, Guid[] fieldIds)
        {
            return ToNumber(Read(item, fieldIds));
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
            return ToDate(Read(item, fieldIds));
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
            return ToBoolean(Read(item, fieldIds));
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
        private static string Read(ObjectEntity item, Guid[] fieldIds)
        {
            if (item is null || fieldIds is null)
            {
                return null;
            }

            foreach (var fieldId in fieldIds)
            {
                var data = CoreHub.ValueManager.GetValue(item.Id, fieldId)?.Data;

                if (!string.IsNullOrWhiteSpace(data))
                {
                    return data;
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
        }

        /// <summary>
        /// The attribute of the fields of one name.
        /// </summary>
        /// <typeparam name="TValue">The type the values compare as.</typeparam>
        /// <param name="name">The name a statement writes.</param>
        /// <param name="reader">The name of the method of <see cref="ObjectFieldAttributes"/>
        /// that reads the value of an object.</param>
        /// <param name="convert">The conversion of a stored value.</param>
        /// <param name="fieldIds">The fields of the name.</param>
        private sealed class FieldAttribute<TValue>(string name, string reader, Func<string, TValue> convert, Guid[] fieldIds)
            : IWqlResolvedAttribute<ObjectEntity>, IFieldAttribute
        {
            private static readonly MethodInfo ContainsMethod = typeof(Enumerable).GetMethods()
                .First(x => x.Name == nameof(Enumerable.Contains) && x.GetParameters().Length == 2)
                .MakeGenericMethod(typeof(Guid));

            private readonly MethodInfo _reader = typeof(ObjectFieldAttributes).GetMethod(reader);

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
                return Expression.Call(_reader, item, Expression.Constant(fieldIds));
            }

            /// <summary>
            /// Evaluates a condition against the stored values of the fields and answers the
            /// membership in the objects that meet it. An object without a value meets the
            /// condition as the value none does.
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
                var set = CoreHub.ValueManager
                    .GetValues(new Query<Value>().Where(x => ids.Contains(x.FieldId) && x.Data != null && x.Data != ""))
                    .GroupBy(x => x.ObjectId)
                    .Where(x => Meets(convert(x.First().Data)) != none)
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
