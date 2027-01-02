using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// The estimate of an object in story points, read from and written to the estimate field
    /// of its class.
    /// </summary>
    /// <remarks>
    /// The estimate is no column of the object: a class that estimates declares a field of the
    /// type <see cref="FieldType.Estimate"/>, and its first active one (inherited fields
    /// included, closest class first, as <see cref="ClassFields"/> lists them) holds the
    /// points, the way the first <see cref="FieldType.Priority"/> field holds the priority. A
    /// class without one carries no estimate, and the Scrum views count its objects instead of
    /// summing points (WebExpress's <c>RestApiScrumEstimate</c>).
    /// </remarks>
    public static class ObjectEstimate
    {
        /// <summary>
        /// Returns the field that holds the estimate of the objects of a class.
        /// </summary>
        /// <param name="classId">The class.</param>
        /// <returns>The first active estimate field, or <see langword="null"/> when the class
        /// carries no estimate.</returns>
        public static Field Field(Guid classId)
        {
            return ClassFields.Active(classId).FirstOrDefault(x => x.FieldType == FieldType.Estimate);
        }

        /// <summary>
        /// Returns the estimate of an object.
        /// </summary>
        /// <param name="object">The object.</param>
        /// <returns>The points; zero when the object can be estimated but is not yet;
        /// <see langword="null"/> when its class carries no estimate.</returns>
        public static int? Of(ObjectEntity @object)
        {
            return @object is null
                ? null
                : Of([@object]).GetValueOrDefault(@object.Id);
        }

        /// <summary>
        /// Returns the estimates of several objects, reading their values in one go.
        /// </summary>
        /// <param name="objects">The objects.</param>
        /// <returns>The estimate per object id, as <see cref="Of(ObjectEntity)"/> answers it.</returns>
        public static IReadOnlyDictionary<Guid, int?> Of(IEnumerable<ObjectEntity> objects)
        {
            var list = (objects ?? []).Where(x => x is not null).ToList();
            var fields = list
                .Select(x => x.ClassId)
                .Distinct()
                .ToDictionary(x => x, Field);
            var estimated = list.Where(x => fields[x.ClassId] is not null).ToList();
            var data = estimated.Count == 0
                ? new Dictionary<(Guid, Guid), string>()
                : CoreHub.ValueManager.GetData
                (
                    estimated.Select(x => x.Id),
                    fields.Values.OfType<Field>().Select(x => x.Id).Distinct()
                );
            var result = new Dictionary<Guid, int?>(list.Count);

            foreach (var item in list)
            {
                var field = fields[item.ClassId];

                result[item.Id] = field is null
                    ? null
                    : Parse(data.TryGetValue((item.Id, field.Id), out var value) ? value : null);
            }

            return result;
        }

        /// <summary>
        /// Writes the estimate of an object into the estimate field of its class, as a commit
        /// of the acting identity.
        /// </summary>
        /// <param name="object">The object.</param>
        /// <param name="points">The points, or <see langword="null"/> to clear the estimate.</param>
        /// <param name="identityId">The identity acting; <see cref="Guid.Empty"/> records the
        /// change without actor.</param>
        /// <returns><see langword="true"/> when written; <see langword="false"/> when the class
        /// carries no estimate.</returns>
        /// <exception cref="UniqueValueException">The estimate is another object's in a unique field.</exception>
        public static bool Set(ObjectEntity @object, int? points, Guid identityId)
        {
            var field = @object is null ? null : Field(@object.ClassId);

            if (field is null)
            {
                return false;
            }

            var data = points is int value && value >= 0
                ? value.ToString(CultureInfo.InvariantCulture)
                : string.Empty;

            using var held = ObjectWriteRules.HoldUnique([field]);

            ObjectWriteRules.DemandFree(field, data, @object.Id);

            using (CoreHub.CommitManager.BeginCommit(@object.Id, CommitType.Updated, identityId))
            {
                var existing = CoreHub.ValueManager.GetValue(@object.Id, field.Id);

                if (existing is null)
                {
                    if (data.Length > 0)
                    {
                        CoreHub.ValueManager.Add(new Value
                        {
                            ObjectId = @object.Id,
                            FieldId = field.Id,
                            Data = data,
                            Created = DateTime.UtcNow,
                            Updated = DateTime.UtcNow
                        });
                    }
                }
                else if (!string.Equals(existing.Data, data, StringComparison.Ordinal))
                {
                    existing.Data = data;
                    existing.Updated = DateTime.UtcNow;
                    CoreHub.ValueManager.Update(existing);
                }
            }

            return true;
        }

        /// <summary>
        /// Reads the stored form of an estimate field.
        /// </summary>
        /// <param name="data">The stored value: a non-negative whole number, or blank.</param>
        /// <returns>The points; zero for a blank or unreadable value (the estimate input
        /// stores no number for "not estimated").</returns>
        public static int Parse(string data)
        {
            return int.TryParse(data?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var points) && points > 0
                ? points
                : 0;
        }
    }
}
