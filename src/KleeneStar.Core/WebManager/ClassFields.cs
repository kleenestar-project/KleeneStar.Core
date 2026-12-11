using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// The fields of a class that are in use - for the core and the plugins (automation actions).
    /// </summary>
    public static class ClassFields
    {
        /// <summary>
        /// Returns the fields defined by a class and its base classes, closest class first.
        /// </summary>
        /// <remarks>
        /// A field a closer class defines under the name of an inherited field (case ignored)
        /// overrides it: the inherited field is left out, and the form placements of the base
        /// classes stand for the overriding field (<see cref="Overridden"/>).
        /// </remarks>
        /// <param name="classId">The selected class identifier.</param>
        /// <returns>The field definitions in the inheritance chain.</returns>
        public static IEnumerable<Field> All(Guid classId)
        {
            var chain = ClassStructureScope.Resolve(classId, CoreHub.ClassManager.GetClass).Keys.ToArray();
            var overrides = CoreHub.FieldManager.GetOverrides(chain);
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            return [.. chain.SelectMany(id => CoreHub.FieldManager.GetFields(new ClassIdParameter(id)))
                .Where(field => names.Add(NameOf(field)))
                .Select(field => Apply(field, chain, overrides))];
        }

        /// <summary>
        /// Returns the inherited fields a closer class overrides by defining a field of the same
        /// name, each mapped to the field that overrides it.
        /// </summary>
        /// <param name="classId">The selected class identifier.</param>
        /// <returns>The overriding field identifier per overridden field identifier.</returns>
        public static IReadOnlyDictionary<Guid, Guid> Overridden(Guid classId)
        {
            var chain = ClassStructureScope.Resolve(classId, CoreHub.ClassManager.GetClass).Keys.ToArray();
            var closest = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
            var result = new Dictionary<Guid, Guid>();
            foreach (var field in chain.SelectMany(id => CoreHub.FieldManager.GetFields(new ClassIdParameter(id))))
            {
                if (!closest.TryAdd(NameOf(field), field.Id))
                {
                    result[field.Id] = closest[NameOf(field)];
                }
            }

            return result;
        }

        /// <summary>
        /// Returns the name by which fields of different classes are matched.
        /// </summary>
        /// <param name="field">The field.</param>
        /// <returns>The trimmed name, or the identifier of a field without a name.</returns>
        private static string NameOf(Field field)
        {
            return string.IsNullOrWhiteSpace(field.Name) ? field.Id.ToString() : field.Name.Trim();
        }

        /// <summary>
        /// Applies the nearest explicit value of each property without modifying cached fields.
        /// </summary>
        /// <param name="field">The canonical field.</param>
        /// <param name="chain">The selected class followed by its ancestors.</param>
        /// <param name="overrides">The settings stored in the chain.</param>
        /// <returns>An independent effective field projection.</returns>
        public static Field Apply(Field field, IReadOnlyList<Guid> chain, IReadOnlyList<FieldOverride> overrides)
        {
            var result = field.CopyForPresentation();
            result.DisplayName = field.DisplayName ?? field.Name;
            foreach (var classId in chain.TakeWhile(id => id != field.ClassId).Reverse())
            {
                var local = overrides.FirstOrDefault(x => x.ClassId == classId && x.FieldId == field.Id);
                if (local is null) { continue; }
                result.DisplayName = local.Label ?? result.DisplayName;
                result.Required = local.Required ?? result.Required;
                result.HelpText = local.HelpText ?? result.HelpText;
            }
            return result;
        }

        /// <summary>
        /// Returns the active, not deprecated fields of a class.
        /// </summary>
        /// <param name="classId">The class.</param>
        /// <returns>The fields.</returns>
        public static List<Field> Active(Guid classId)
        {
            return [.. All(classId)
                .Where(x => !x.Deprecated && x.State == FieldState.Active)];
        }
    }
}
