using KleeneStar.Model.Entities;
using System;
using System.Linq;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// Puts a new object into the entry state of its workflows.
    /// </summary>
    internal static class WorkflowStart
    {
        /// <summary>
        /// Places every workflow field of an object that holds no state on the first entry state
        /// of its workflow (<see cref="IWorkflowManager.GetTargetStatuses"/> with no current
        /// state), stored as the state name like a transition stores it. A field with a state (a
        /// template preset, an API payload) and a workflow without entry state keep what they
        /// have.
        /// </summary>
        /// <param name="object">The object.</param>
        public static void Apply(Model.Entities.Object @object)
        {
            var fields = ClassFields.All(@object.ClassId)
                .Where(f => !f.Deprecated && f.State == FieldState.Active && f.FieldType == FieldType.Workflow && f.WorkflowId.HasValue);

            foreach (var field in fields)
            {
                var workflow = CoreHub.WorkflowManager.GetWorkflowWithStructure(field.WorkflowId.Value);
                var entry = workflow is null ? null : CoreHub.WorkflowManager.GetTargetStatuses(workflow, null).FirstOrDefault();

                if (entry is null)
                {
                    continue;
                }

                var existing = CoreHub.ValueManager.GetValue(@object.Id, field.Id);

                if (existing is null)
                {
                    CoreHub.ValueManager.Add(new Value
                    {
                        ObjectId = @object.Id,
                        FieldId = field.Id,
                        Data = entry.Name,
                        Created = DateTime.UtcNow,
                        Updated = DateTime.UtcNow
                    });
                }
                else if (string.IsNullOrWhiteSpace(existing.Data))
                {
                    existing.Data = entry.Name;
                    existing.Updated = DateTime.UtcNow;
                    CoreHub.ValueManager.Update(existing);
                }
            }
        }
    }
}
