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
        /// <param name="classId">The selected class identifier.</param>
        /// <returns>The field definitions in the inheritance chain.</returns>
        public static IEnumerable<Field> All(Guid classId)
        {
            return ClassStructureScope.Resolve(classId, CoreHub.ClassManager.GetClass).Keys
                .SelectMany(id => CoreHub.FieldManager.GetFields(new ClassIdParameter(id)));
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
