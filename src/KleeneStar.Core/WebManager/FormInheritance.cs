using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// Composes standard forms across a class inheritance chain without copying persisted definitions.
    /// </summary>
    public static class FormInheritance
    {
        /// <summary>
        /// Returns the logical standard slot of a form, or null for a custom form.
        /// </summary>
        /// <param name="form">The form definition.</param>
        /// <returns>The standard slot identifier.</returns>
        private static string Slot(Form form)
        {
            return form.FormType != FormType.Default ? form.FormType.ToString()
                : string.Equals(form.Name, FormManager.StandardFormName, StringComparison.OrdinalIgnoreCase)
                    ? FormManager.StandardFormName : null;
        }

        /// <summary>
        /// Returns one representative per standard slot and every custom form in the inheritance chain.
        /// </summary>
        /// <param name="classId">The selected class.</param>
        /// <returns>The closest definitions for standard slots and the custom definitions.</returns>
        public static IReadOnlyList<Form> GetForms(Guid classId)
        {
            var slots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var forms = new List<Form>();
            foreach (var id in ClassStructureScope.Resolve(classId, CoreHub.ClassManager.GetClass).Keys)
            {
                foreach (var form in CoreHub.FormManager.GetForms(new ClassIdParameter(id)).OrderBy(x => x.Id))
                {
                    var slot = Slot(form);
                    if (slot is null || slots.Add(slot))
                    {
                        forms.Add(form);
                    }
                }
            }

            return forms;
        }

        /// <summary>
        /// Returns the forms displayed in the class overview and counted in its sidebar.
        /// </summary>
        /// <param name="classId">The selected class.</param>
        /// <returns>The visible form definitions without the legacy untyped standard slot.</returns>
        internal static IEnumerable<Form> GetOverviewForms(Guid classId)
        {
            return GetForms(classId).Where(form => Slot(form) != FormManager.StandardFormName);
        }

        /// <summary>
        /// Counts, per field, the forms of the class overview that place it in their effective
        /// structure (contributions of base classes included, each form counted once).
        /// </summary>
        /// <param name="classId">The selected class.</param>
        /// <returns>
        /// The number of forms per field identifier; a field no form places is missing.
        /// </returns>
        public static IReadOnlyDictionary<Guid, int> CountPlacements(Guid classId)
        {
            var counts = new Dictionary<Guid, int>();
            foreach (var form in GetOverviewForms(classId))
            {
                var structure = GetStructure(form.Id);
                var placed = WebControl.ObjectFieldSheet
                    .Flatten((structure?.Tabs ?? []).SelectMany(x => x.Elements ?? []))
                    .Select(x => x.FieldId)
                    .ToHashSet();

                foreach (var fieldId in placed)
                {
                    counts[fieldId] = counts.GetValueOrDefault(fieldId) + 1;
                }
            }

            return counts;
        }

        /// <summary>
        /// Loads a form with the active contributions of matching standard forms in its base classes.
        /// </summary>
        /// <param name="formId">The local representative form identifier.</param>
        /// <returns>A detached effective form, or null when the form does not exist.</returns>
        public static Form GetStructure(Guid formId)
        {
            var form = CoreHub.FormManager.GetFormWithStructure(formId);
            if (form is null || Slot(form) is not string slot)
            {
                return form;
            }

            var tabs = new List<FormTab>();
            foreach (var id in ClassStructureScope.Resolve(form.ClassId, CoreHub.ClassManager.GetClass).Keys.Reverse())
            {
                var contribution = id == form.ClassId ? form : CoreHub.FormManager
                    .GetForms(new ClassIdParameter(id))
                    .Where(x => Slot(x) == slot && x.State == FormState.Active)
                    .OrderBy(x => x.Id)
                    .Select(x => CoreHub.FormManager.GetFormWithStructure(x.Id))
                    .FirstOrDefault();
                if (contribution is null)
                {
                    continue;
                }

                foreach (var tab in contribution.Tabs.OrderBy(x => x.Position))
                {
                    tab.Position = tabs.Count;
                    tabs.Add(tab);
                }
            }

            var seen = new HashSet<Guid>();
            for (var index = tabs.Count - 1; index >= 0; index--)
            {
                tabs[index].Elements = Narrow(tabs[index].Elements, seen);
            }

            form.Tabs = tabs.Where(tab => tab.Elements.Count > 0 || tab.FormId == form.Id).ToList();
            return form;
        }
        /// <summary>
        /// Removes base placements superseded by field references in a closer class.
        /// </summary>
        /// <param name="elements">The detached nodes to filter.</param>
        /// <param name="seen">The field identifiers already supplied by closer definitions.</param>
        /// <returns>The remaining nodes in their original order.</returns>
        private static List<FormElement> Narrow(IEnumerable<FormElement> elements, HashSet<Guid> seen)
        {
            var result = new List<FormElement>();
            foreach (var element in elements.OrderBy(x => x.Position))
            {
                if (element is FormFieldRefElement field && seen.Add(field.FieldId))
                {
                    result.Add(element);
                }
                else if (element is FormGroupElement group)
                {
                    var wasEmpty = group.Children.Count == 0;
                    group.Children = Narrow(group.Children, seen);
                    if (wasEmpty || group.Children.Count > 0)
                    {
                        result.Add(group);
                    }
                }
            }

            return result;
        }
    }
}
