using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebDashboard
{
    /// <summary>
    /// Reads the state of many objects at once and turns objects into the entries of a list
    /// widget, the way the overviews and the start page show them.
    /// </summary>
    /// <remarks>
    /// The state of an object is the value of its class's workflow field, read in bulk
    /// (<see cref="ObjectBoardProjection.ReadValues"/>) - one read per widget rather than one per
    /// object. An object whose class has no workflow has no state.
    /// </remarks>
    public sealed class ObjectWidgetStates
    {
        private readonly Dictionary<Guid, ObjectBoardClassContext> _contexts = [];
        private readonly IReadOnlyDictionary<Guid, StatusCategory> _categories;
        private readonly Func<Guid, Field, string> _values;

        /// <summary>
        /// Reads the states of the given objects.
        /// </summary>
        /// <param name="objects">The objects.</param>
        public ObjectWidgetStates(IReadOnlyCollection<ObjectEntity> objects)
        {
            _categories = ObjectBoardProjection.GetOrderedCategories().ToDictionary(x => x.Id);

            foreach (var classId in objects.Select(x => x.ClassId).Distinct())
            {
                var @class = CoreHub.ClassManager.GetClass(classId);

                _contexts[classId] = @class is null ? null : ObjectBoardProjection.BuildClassContext(@class);
            }

            _values = ObjectBoardProjection.ReadValues(objects, _contexts.Values);
        }

        /// <summary>
        /// Returns the state an object is in.
        /// </summary>
        /// <param name="object">The object.</param>
        /// <returns>The status and its category; either is <see langword="null"/> when unknown.</returns>
        public (Status Status, StatusCategory Category) Of(ObjectEntity @object)
        {
            var context = _contexts.GetValueOrDefault(@object.ClassId);
            var data = _values(@object.Id, context?.WorkflowField);

            if (context?.WorkflowField is null || string.IsNullOrWhiteSpace(data))
            {
                return (null, null);
            }

            var normalized = ObjectBoardProjection.Normalize(data);
            var status = context.Statuses.FirstOrDefault(s => ObjectBoardProjection.Normalize(s.Name) == normalized)
                ?? context.Statuses.FirstOrDefault(s => string.Equals(s.Id.ToString(), data, StringComparison.OrdinalIgnoreCase));

            return (status, ObjectBoardProjection.ResolveCategory(data, context, _categories));
        }

        /// <summary>
        /// Returns whether an object is in a state of the category done.
        /// </summary>
        /// <param name="object">The object.</param>
        /// <returns><see langword="true"/> when the object is done.</returns>
        public bool IsDone(ObjectEntity @object)
        {
            return ObjectBoardProjection.Normalize(Of(@object).Category?.Name) == "done";
        }

        /// <summary>
        /// Returns the tone a status category is shown in.
        /// </summary>
        /// <param name="category">The category, or <see langword="null"/>.</param>
        /// <returns>The tone, for example <c>success</c>.</returns>
        public static string Tone(StatusCategory category)
        {
            return ObjectBoardProjection.CategoryColorCss(category).Replace("wx-color-", string.Empty);
        }

        /// <summary>
        /// Turns an object into the entry of a list: its summary leading to it, its key and - on
        /// a board spanning workspaces - its workspace below, and its state at the end.
        /// </summary>
        /// <param name="object">The object.</param>
        /// <param name="context">The board.</param>
        /// <param name="date">The moment the entry names, by default when the object last changed.</param>
        /// <returns>The entry.</returns>
        public DashboardWidgetItem Item(ObjectEntity @object, DashboardWidgetContext context, DateTime? date = null)
        {
            var (status, category) = Of(@object);
            var workspace = context.SpansWorkspaces
                ? context.Workspaces.FirstOrDefault(x => x.Id == @object.WorkspaceId)?.Name
                : null;

            return new DashboardWidgetItem
            {
                Title = string.IsNullOrWhiteSpace(@object.Summary) ? @object.Key : @object.Summary,
                Uri = context.Link(@object),
                Icon = ObjectIcon.Uri(@object),
                Meta = string.Join(" · ", new[] { @object.Key, workspace }.Where(x => !string.IsNullOrWhiteSpace(x))),
                Date = date ?? @object.Updated,
                DateStyle = "relative",
                Badge = status?.Name ?? (category is null ? null : ObjectBoardProjection.CategoryLabel(category)),
                Tone = category is null ? null : Tone(category)
            };
        }
    }
}
