using KleeneStar.Core.WebQuickfilter;
using KleeneStar.Core.WebManager;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using WebExpress.WebIndex.Queries;
using WebExpress.WebIndex.Wql;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebControl
{
    /// <summary>
    /// Resolves the configuration and selectable paths of cascading reference fields.
    /// </summary>
    internal static class CascadingReference
    {
        private const string ChildrenSource = "children";
        private const string DerivedClassesSource = "derivedClasses";
        internal const string ReferenceSource = "reference";
        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

        /// <summary>
        /// Describes one level of the path.
        /// </summary>
        /// <param name="Name">The label of the level.</param>
        /// <param name="Wql">The optional object filter.</param>
        /// <param name="ReferenceFieldId">The field identifier written by earlier versions.</param>
        /// <param name="Source">The source linking this level to the previous selection.</param>
        internal sealed record Level(string Name, string Wql, Guid? ReferenceFieldId, string Source);

        /// <summary>
        /// Reads an ordered configuration and checks its structural requirements.
        /// </summary>
        /// <param name="json">The stored level configuration.</param>
        /// <returns>The configured levels, or an empty list when they are invalid.</returns>
        internal static IReadOnlyList<Level> Read(string json)
        {
            try
            {
                var levels = JsonSerializer.Deserialize<Level[]>(json ?? "[]", JsonOptions);
                if (levels is not { Length: >= 2 }
                    || levels.Any(level => string.IsNullOrWhiteSpace(level?.Name))
                    || levels[0].ReferenceFieldId is not null || levels[0].Source is not null)
                {
                    return [];
                }

                return levels.Skip(1).All(level => level.Source switch
                    {
                        ChildrenSource or DerivedClassesSource or ReferenceSource => level.ReferenceFieldId is null,
                        null => level.ReferenceFieldId is Guid id && id != Guid.Empty,
                        _ => false
                    })
                    ? [.. levels.Select((level, index) => index > 0 && level.Source is null
                        ? level with { Source = ReferenceSource, ReferenceFieldId = null } : level)]
                    : [];
            }
            catch (JsonException)
            {
                return [];
            }
        }

        /// <summary>
        /// Reads a list of object IDs submitted by a cascading reference picker.
        /// </summary>
        /// <param name="text">The semicolon or comma separated IDs.</param>
        /// <returns>The ordered IDs, or null for malformed data.</returns>
        internal static Guid[] ReadPath(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return [];
            }

            var parts = text.Split([';', ','], StringSplitOptions.TrimEntries);
            return parts.All(part => Guid.TryParse(part, out var id) && id != Guid.Empty)
                ? parts.Select(Guid.Parse).ToArray() : null;
        }

        /// <summary>
        /// Reads the active reference fields and their assigned targets on the selected object.
        /// </summary>
        /// <param name="db">The database context.</param>
        /// <param name="objectId">The preceding selected object.</param>
        /// <returns>The reference fields that contain at least one object ID.</returns>
        internal static IReadOnlyList<(Field Field, Guid[] Targets)> ReadReferences(KleeneStarDbContext db, Guid objectId)
        {
            var classId = db.Objects.Where(item => item.Id == objectId).Select(item => (Guid?)item.ClassId).FirstOrDefault();
            if (classId is not Guid owner)
            {
                return [];
            }

            var fields = ClassFields.Active(owner).Where(field => field.FieldType == FieldType.Reference)
                .ToDictionary(field => field.Id);
            var ids = fields.Keys.ToArray();
            return [.. db.Values.Where(value => value.ObjectId == objectId && ids.Contains(value.FieldId))
                .Select(value => new { value.FieldId, value.Data }).AsEnumerable()
                .GroupBy(value => value.FieldId)
                .Select(group => (Field: fields[group.Key], Targets: group.SelectMany(value => ReadPath(value.Data) ?? []).Distinct().ToArray()))
                .Where(entry => entry.Targets.Length > 0)
                .OrderBy(entry => entry.Field.DisplayName ?? entry.Field.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(entry => entry.Field.Id)];
        }

        /// <summary>
        /// Validates that every selected object meets the filter and reference requirement of its level.
        /// </summary>
        /// <param name="db">The database context.</param>
        /// <param name="levels">The stored configuration.</param>
        /// <param name="path">The selected prefix or complete path.</param>
        /// <returns>True when all selected objects are valid and readable.</returns>
        internal static bool Matches(KleeneStarDbContext db, IReadOnlyList<Level> levels, IReadOnlyList<Guid> path)
        {
            if (path.Count > levels.Count)
            {
                return false;
            }

            for (var index = 0; index < path.Count; index++)
            {
                var id = path[index];
                var allowed = Candidates(db, levels[index], index == 0 ? null : path[index - 1]);
                if (!CoreHub.ObjectManager.GetObjects(allowed.WhereEquals(item => item.Id, id), db).Any())
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Builds the database query for a level before search and paging are applied.
        /// </summary>
        /// <param name="db">The database context.</param>
        /// <param name="level">The configured level.</param>
        /// <param name="parent">The selected object on the previous level, if any.</param>
        /// <param name="referenceFieldId">The optional selected field on the previous object.</param>
        /// <returns>The query that applies the level filter and configured source.</returns>
        internal static IQuery<ObjectEntity> Candidates(KleeneStarDbContext db, Level level, Guid? parent, Guid? referenceFieldId = null)
        {
            var query = new Query<ObjectEntity>() as IQuery<ObjectEntity>;
            if (!string.IsNullOrWhiteSpace(level.Wql))
            {
                var statement = WqlWithin.CreateParser<ObjectEntity>().Parse(level.Wql);
                if (statement is null || statement.HasErrors || statement.Filter is null)
                {
                    return query.Where(_ => false);
                }
                query = statement.ToQuery(WqlQueryMode.Translatable);
            }

            if (parent is not Guid previous)
            {
                return query;
            }

            if (level.Source == ChildrenSource)
            {
                return query.Where(item => item.ParentId == previous);
            }

            if (level.Source == DerivedClassesSource)
            {
                var baseClassId = db.Objects.Where(item => item.Id == previous)
                    .Select(item => (Guid?)item.ClassId).FirstOrDefault();
                return baseClassId is Guid classId
                    ? query.Where(item => db.Classes.Any(candidate =>
                        candidate.Id == item.ClassId && candidate.InheritedId == classId))
                    : query.Where(_ => false);
            }

            var targets = ReadReferences(db, previous)
                .Where(entry => referenceFieldId is null || entry.Field.Id == referenceFieldId)
                .SelectMany(entry => entry.Targets).Distinct().ToArray();
            return query.Where(item => targets.Contains(item.Id));
        }
    }
}
