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
            return GetStructure(formId, out _);
        }

        /// <summary>
        /// Loads a form with the active contributions of matching standard forms in its base classes.
        /// A tab named like a tab of a base class (case ignored) extends that tab: its elements
        /// follow the inherited ones instead of opening a tab of the same name a second time.
        /// </summary>
        /// <param name="formId">The local representative form identifier.</param>
        /// <param name="inherited">
        /// Per effective tab identifier, the number of leading top-level elements base classes
        /// contribute to it; a tab the form alone defines is missing.
        /// </param>
        /// <returns>A detached effective form, or null when the form does not exist.</returns>
        public static Form GetStructure(Guid formId, out IReadOnlyDictionary<Guid, int> inherited)
        {
            var counts = new Dictionary<Guid, int>();
            inherited = counts;

            var form = CoreHub.FormManager.GetFormWithStructure(formId);
            if (form is null || Slot(form) is not string slot)
            {
                return form;
            }

            // the contributions from the oldest ancestor to the form itself
            var contributions = new List<Form>();
            foreach (var id in ClassStructureScope.Resolve(form.ClassId, CoreHub.ClassManager.GetClass).Keys.Reverse())
            {
                var contribution = id == form.ClassId ? form : CoreHub.FormManager
                    .GetForms(new ClassIdParameter(id))
                    .Where(x => Slot(x) == slot && x.State == FormState.Active)
                    .OrderBy(x => x.Id)
                    .Select(x => CoreHub.FormManager.GetFormWithStructure(x.Id))
                    .FirstOrDefault();
                if (contribution is not null)
                {
                    contributions.Add(contribution);
                }
            }

            // a placement of an overridden field stands for the field that overrides it, and a
            // field reference of a closer class supersedes the placements of its base classes
            var placements = ClassFields.Placements(form.ClassId);
            var seen = new HashSet<Guid>();
            for (var index = contributions.Count - 1; index >= 0; index--)
            {
                foreach (var tab in contributions[index].Tabs.OrderBy(x => x.Position).Reverse())
                {
                    tab.Elements = Narrow(tab.Elements, seen, placements);
                }
            }

            var tabs = new List<FormTab>();
            var byName = new Dictionary<string, FormTab>(StringComparer.OrdinalIgnoreCase);
            foreach (var contribution in contributions)
            {
                var local = contribution.Id == form.Id;
                var opened = new List<FormTab>();
                foreach (var tab in contribution.Tabs.OrderBy(x => x.Position))
                {
                    if (!byName.TryGetValue(Key(tab), out var target))
                    {
                        tabs.Add(tab);
                        opened.Add(tab);
                        if (!local)
                        {
                            counts[tab.Id] = tab.Elements.Count;
                        }

                        continue;
                    }

                    var elements = target.Elements.OrderBy(x => x.Position)
                        .Concat(tab.Elements.OrderBy(x => x.Position)).ToList();
                    for (var position = 0; position < elements.Count; position++)
                    {
                        elements[position].Position = position;
                    }

                    target.Elements = elements;
                    if (!local)
                    {
                        counts[target.Id] = elements.Count;
                    }
                    else if (target.FormId != form.Id)
                    {
                        // the form extends the inherited tab, so the merged tab is (also) its own
                        var count = counts[target.Id];
                        counts.Remove(target.Id);
                        target.Id = tab.Id;
                        target.FormId = tab.FormId;
                        counts[target.Id] = count;
                    }
                }

                // a tab extends the tabs of base classes, never a sibling of its own form
                foreach (var tab in opened)
                {
                    byName.TryAdd(Key(tab), tab);
                }
            }

            form.Tabs = tabs.Where(tab => tab.Elements.Count > 0 || tab.FormId == form.Id).ToList();
            for (var position = 0; position < form.Tabs.Count; position++)
            {
                form.Tabs[position].Position = position;
            }

            foreach (var id in counts.Where(x => x.Value == 0 || form.Tabs.All(tab => tab.Id != x.Key)).Select(x => x.Key).ToList())
            {
                counts.Remove(id);
            }

            return form;
        }

        /// <summary>
        /// Returns the name by which tabs of different classes are matched.
        /// </summary>
        /// <param name="tab">The tab.</param>
        /// <returns>The trimmed name.</returns>
        private static string Key(FormTab tab)
        {
            return tab.Name?.Trim() ?? string.Empty;
        }

        /// <summary>
        /// Removes inaccessible fields and placements superseded by a closer class.
        /// </summary>
        /// <param name="elements">The detached nodes to filter.</param>
        /// <param name="seen">The field identifiers already supplied by closer definitions.</param>
        /// <param name="placements">The effective field for each visible placement.</param>
        /// <returns>The remaining nodes in their original order.</returns>
        private static List<FormElement> Narrow(IEnumerable<FormElement> elements, HashSet<Guid> seen, IReadOnlyDictionary<Guid, Guid> placements)
        {
            var result = new List<FormElement>();
            foreach (var element in elements.OrderBy(x => x.Position))
            {
                if (element is FormFieldRefElement field)
                {
                    if (!placements.TryGetValue(field.FieldId, out var overriding))
                    {
                        continue;
                    }

                    if (overriding != field.FieldId)
                    {
                        // the presentation set for the inherited field does not carry over
                        field.FieldId = overriding;
                        field.Field = null;
                        field.LabelOverride = null;
                        field.RequiredOverride = null;
                        field.HelpOverride = null;
                    }

                    if (seen.Add(field.FieldId))
                    {
                        result.Add(element);
                    }
                }
                else if (element is FormGroupElement group)
                {
                    var wasEmpty = group.Children.Count == 0;
                    group.Children = Narrow(group.Children, seen, placements);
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
