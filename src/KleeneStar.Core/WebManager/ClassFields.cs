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
            var classes = ClassStructureScope.Resolve(classId, CoreHub.ClassManager.GetClass);
            var chain = classes.Keys.ToArray();
            var overrides = CoreHub.FieldManager.GetOverrides(chain);
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            return [.. Visible(classes, classId)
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
            return Placements(classId).Where(x => x.Key != x.Value).ToDictionary();
        }

        /// <summary>
        /// Maps each visible field reference to the closest definition of its name.
        /// </summary>
        /// <param name="classId">The class receiving the form placements.</param>
        /// <returns>The effective field identifier for each visible placement.</returns>
        internal static IReadOnlyDictionary<Guid, Guid> Placements(Guid classId)
        {
            var classes = ClassStructureScope.Resolve(classId, CoreHub.ClassManager.GetClass);
            var closest = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
            var result = new Dictionary<Guid, Guid>();
            foreach (var field in Visible(classes, classId))
            {
                var name = NameOf(field);
                closest.TryAdd(name, field.Id);
                result[field.Id] = closest[name];
            }

            return result;
        }

        /// <summary>
        /// Enumerates local fields and eligible inherited fields before resolving name collisions.
        /// </summary>
        /// <param name="classes">The inheritance chain in order of precedence.</param>
        /// <param name="classId">The receiving class.</param>
        /// <param name="resolveWorkspace">
        /// Reads a workspace by id, so a workspace about to be stored can be judged; null reads
        /// the stored workspaces.
        /// </param>
        /// <returns>The visible fields in precedence order.</returns>
        internal static IEnumerable<Field> Visible(IReadOnlyDictionary<Guid, Class> classes, Guid classId, Func<Guid, Workspace> resolveWorkspace = null)
        {
            // every intermediate class must receive a field before it can pass it on
            var descendants = new Dictionary<Guid, Class>();
            foreach (var source in classes.Values)
            {
                var local = source.Id == classId;
                var shared = descendants.Values.All(x => ClassInheritance.SharesTenant(source, x, resolveWorkspace));
                descendants.TryAdd(source.WorkspaceId, source);
                foreach (var field in CoreHub.FieldManager.GetFields(new ClassIdParameter(source.Id)))
                {
                    if (local || ClassInheritance.Reaches(field.AccessModifier, shared))
                    {
                        yield return field;
                    }
                }
            }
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
