using KleeneStar.Core.WebManager;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using WebExpress.WebIndex.Queries;
using WebExpress.WebIndex.Wql;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebQuickfilter
{
    /// <summary>
    /// The filter of a reference field (<see cref="Field.Wql"/>): which objects it may refer to,
    /// depending on what the other fields of the object say.
    /// </summary>
    /// <remarks>
    /// <para>A filter names another field of the class in braces:
    /// <c>DeviceType.Key = {Device Type}</c>. In its place stands the key of the object that field
    /// refers to, or the text it holds. While the field is empty nothing is offered, so the
    /// choices follow one after the other.</para>
    /// <para>The selection, the endpoint behind it and every writer of an object ask here, so what
    /// is not offered is not stored either. References an object carries already are no new
    /// decision: they stay when the filter or the target changes, until a field the filter depends
    /// on is changed.</para>
    /// </remarks>
    public static partial class ReferenceFilter
    {
        /// <summary>
        /// The types of the fields a filter may depend on: one value that compares as a text, or
        /// one object.
        /// </summary>
        private static readonly FieldType[] _sources =
        [
            FieldType.Reference, FieldType.Text, FieldType.Selection, FieldType.Choice, FieldType.Radio, FieldType.Tile, FieldType.Priority
        ];

        /// <summary>
        /// Finds a direct comparison with a field in braces.
        /// </summary>
        [GeneratedRegex(@"(?<path>[\p{L}\p{N}_.]+)\s*(=|!=|<>)\s*$")]
        private static partial Regex ComparisonRegex();

        /// <summary>
        /// Returns the names of the fields a filter depends on.
        /// </summary>
        /// <param name="wql">The filter.</param>
        /// <returns>The names, each once.</returns>
        public static IReadOnlyList<string> SourceNames(string wql)
        {
            return [.. Parts(wql).Where(x => x.Source).Select(x => x.Text).Distinct(StringComparer.OrdinalIgnoreCase)];
        }

        /// <summary>
        /// Returns the fields the filter of a reference field depends on.
        /// </summary>
        /// <param name="field">The reference field.</param>
        /// <param name="classId">The class of the object, or <see langword="null"/> for the one of
        /// the field.</param>
        /// <returns>The fields; one that no longer exists is left out.</returns>
        public static IReadOnlyList<Field> Sources(Field field, Guid? classId = null)
        {
            var names = field?.FieldType == FieldType.Reference ? SourceNames(field.Wql) : [];

            return names.Count == 0 ? [] : [.. ClassFields.Active(classId ?? field.ClassId).Where(x => names.Contains(x.Name, StringComparer.OrdinalIgnoreCase))];
        }

        /// <summary>
        /// Returns the parameter a request for the offered objects carries the value of a field
        /// the filter depends on in.
        /// </summary>
        /// <param name="source">The field the filter depends on.</param>
        /// <returns>The name of the parameter.</returns>
        public static string SourceParameter(Field source)
        {
            return $"source_{source.Id:N}";
        }

        /// <summary>
        /// Writes the values of the other fields into a filter.
        /// </summary>
        /// <param name="field">The reference field.</param>
        /// <param name="value">Reads the stored value of a field.</param>
        /// <param name="classId">The class of the object, or <see langword="null"/> for the one of
        /// the field.</param>
        /// <returns>The expression, or <see langword="null"/> while a field it depends on is empty
        /// or does not exist.</returns>
        public static string Bind(Field field, Func<Field, string> value, Guid? classId = null)
        {
            ArgumentNullException.ThrowIfNull(field);

            var sources = Sources(field, classId);
            var result = new StringBuilder();

            foreach (var (text, isSource) in Parts(field.Wql))
            {
                if (!isSource)
                {
                    result.Append(text);

                    continue;
                }

                var source = sources.FirstOrDefault(x => string.Equals(x.Name, text, StringComparison.OrdinalIgnoreCase));
                var data = source is null ? null : Comparable(source, value?.Invoke(source));

                if (string.IsNullOrWhiteSpace(data))
                {
                    return null;
                }

                result.Append(Quote(data));
            }

            return result.ToString();
        }

        /// <summary>
        /// Returns the objects a reference field with a filter may refer to.
        /// </summary>
        /// <param name="field">The reference field.</param>
        /// <param name="value">Reads the stored value of a field the filter depends on.</param>
        /// <param name="classId">The class of the object, or <see langword="null"/> for the one of
        /// the field.</param>
        /// <returns>The query, or <see langword="null"/> when nothing is offered: a field it
        /// depends on is empty, or the filter no longer parses.</returns>
        public static IQuery<ObjectEntity> Query(Field field, Func<Field, string> value, Guid? classId = null)
        {
            if (Bind(field, value, classId) is not { } wql)
            {
                return null;
            }

            var statement = WqlWithin.CreateParser<ObjectEntity>().Parse(wql);

            return statement is null || statement.HasErrors || statement.Filter is null ? null : statement.ToQuery(WqlQueryMode.Translatable);
        }

        /// <summary>
        /// Returns the reference fields of an object whose value a write would leave outside their
        /// filter.
        /// </summary>
        /// <param name="classId">The class of the object.</param>
        /// <param name="objectId">The object, or <see cref="Guid.Empty"/> for a new one.</param>
        /// <param name="written">The values about to be written, by field and in storage form.</param>
        /// <returns>The fields; empty when the write may take place.</returns>
        public static IReadOnlyList<Field> Refused(Guid classId, Guid objectId, IReadOnlyDictionary<Guid, string> written)
        {
            ArgumentNullException.ThrowIfNull(written);

            var refused = new List<Field>();

            if (written.Count == 0)
            {
                return refused;
            }

            var stored = new Dictionary<Guid, string>();

            string before(Field field)
            {
                if (objectId == Guid.Empty)
                {
                    return null;
                }

                if (!stored.TryGetValue(field.Id, out var data))
                {
                    stored[field.Id] = data = CoreHub.ValueManager.GetValue(objectId, field.Id)?.Data;
                }

                return data;
            }

            string after(Field field) => written.TryGetValue(field.Id, out var data) ? data : before(field);

            foreach (var field in ClassFields.Active(classId).Where(x => x.FieldType == FieldType.Reference && !string.IsNullOrWhiteSpace(x.Wql)))
            {
                var sources = Sources(field, classId);

                if (!written.ContainsKey(field.Id) && !sources.Any(x => written.ContainsKey(x.Id)))
                {
                    continue;
                }

                var ids = (ObjectFieldAttributes.ReferencedIds(after(field)) ?? []).ToHashSet();

                // what stood there before is judged again only when the choice it depends on changed
                if (!sources.Any(x => !string.Equals(before(x) ?? string.Empty, after(x) ?? string.Empty, StringComparison.Ordinal)))
                {
                    ids.ExceptWith(ObjectFieldAttributes.ReferencedIds(before(field)) ?? []);
                }

                if (ids.Count > 0 && Allowed(field, ids, after, classId).Count < ids.Count)
                {
                    refused.Add(field);
                }
            }

            return refused;
        }

        /// <summary>
        /// Returns those of some objects a reference field may refer to.
        /// </summary>
        /// <param name="field">The reference field.</param>
        /// <param name="ids">The objects.</param>
        /// <param name="value">Reads the stored value of a field the filter depends on.</param>
        /// <param name="classId">The class of the object, or <see langword="null"/> for the one of
        /// the field.</param>
        /// <returns>The objects the filter selects, as far as the caller may read them.</returns>
        public static IReadOnlySet<Guid> Allowed(Field field, IReadOnlyCollection<Guid> ids, Func<Field, string> value, Guid? classId = null)
        {
            var asked = ids.ToArray();

            return Query(field, value, classId) is { } allowed
                ? CoreHub.ObjectManager.GetObjects(allowed.Where(x => asked.Contains(x.Id))).Select(x => x.Id).ToHashSet()
                : new HashSet<Guid>();
        }

        /// <summary>
        /// Checks a filter before it is stored.
        /// </summary>
        /// <param name="classId">The class of the reference field.</param>
        /// <param name="fieldId">The reference field, or <see langword="null"/> for a new one.</param>
        /// <param name="wql">The filter; blank is valid.</param>
        /// <param name="error">The reason when it is not valid: the key of a text, or the message
        /// of the parser.</param>
        /// <param name="argument">What the text names, or <see langword="null"/>.</param>
        /// <returns><see langword="true"/> when the filter may be stored.</returns>
        public static bool TryValidate(Guid classId, Guid? fieldId, string wql, out string error, out string argument)
        {
            const string prefix = "kleenestar.core:field.configure.wql.source.";

            argument = null;

            var fields = ClassFields.Active(classId);
            var left = string.Empty;
            var probe = new StringBuilder();

            foreach (var (text, isSource) in Parts(wql))
            {
                if (!isSource)
                {
                    left = text;
                    probe.Append(text);

                    continue;
                }

                argument = text;

                if (fields.FirstOrDefault(x => string.Equals(x.Name, text, StringComparison.OrdinalIgnoreCase)) is not { } source)
                {
                    error = prefix + "unknown";

                    return false;
                }

                if (!_sources.Contains(source.FieldType) || source.Cardinality == FieldCardinality.Multiple)
                {
                    error = prefix + "type";

                    return false;
                }

                if (fieldId is Guid id && Reaches(source, id, fields, []))
                {
                    error = prefix + "cycle";

                    return false;
                }

                // a reference compares as the summary of its object, which several may share; the
                // braces stand for the key
                if (source.FieldType == FieldType.Reference && ComparisonRegex().Match(left) is { Success: true } comparison
                    && !string.Equals(comparison.Groups["path"].Value.Split('.')[^1], nameof(ObjectEntity.Key), StringComparison.OrdinalIgnoreCase))
                {
                    error = prefix + "key";
                    argument = $"{comparison.Groups["path"].Value}.Key = {{{text}}}";

                    return false;
                }

                probe.Append(Quote("X-1"));
            }

            argument = null;

            return WqlFilter.TryValidate<ObjectEntity>(probe.ToString(), out error);
        }

        /// <summary>
        /// Determines whether the filters lead from a field back to another one.
        /// </summary>
        private static bool Reaches(Field from, Guid to, IReadOnlyList<Field> fields, HashSet<Guid> seen)
        {
            return from.Id == to
                || (seen.Add(from.Id) && from.FieldType == FieldType.Reference
                    && SourceNames(from.Wql).Any(name => fields.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)) is { } next && Reaches(next, to, fields, seen)));
        }

        /// <summary>
        /// Returns what a field is compared as: the key of the object it refers to, else its text.
        /// </summary>
        private static string Comparable(Field field, string data)
        {
            if (field.FieldType != FieldType.Reference)
            {
                return ObjectFieldAttributes.ToText(data);
            }

            // an object the caller may not read is none they chose
            return ObjectFieldAttributes.ReferencedIds(data) is { Count: 1 } ids ? CoreHub.ObjectManager.GetObject(ids[0])?.Key : null;
        }

        /// <summary>
        /// Splits a filter into its text and the fields it names in braces. Braces within a text in
        /// quotes are part of that text.
        /// </summary>
        private static IEnumerable<(string Text, bool Source)> Parts(string wql)
        {
            var text = wql ?? string.Empty;
            var start = 0;
            var quote = '\0';

            for (var i = 0; i < text.Length; i++)
            {
                if (quote != '\0')
                {
                    quote = text[i] == quote ? '\0' : quote;
                }
                else if (text[i] is '"' or '\'')
                {
                    quote = text[i];
                }
                else if (text[i] == '{' && text.IndexOf('}', i) is var end && end > i)
                {
                    if (i > start)
                    {
                        yield return (text[start..i], false);
                    }

                    yield return (text[(i + 1)..end].Trim(), true);

                    i = end;
                    start = end + 1;
                }
            }

            if (start < text.Length)
            {
                yield return (text[start..], false);
            }
        }

        /// <summary>
        /// Writes a text as a WQL literal, in which a quote is written twice.
        /// </summary>
        private static string Quote(string value)
        {
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }
    }
}
