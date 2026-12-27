using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WebPortal
{
    /// <summary>
    /// The urgency a create form opens with.
    /// </summary>
    public static class PortalPriorities
    {
        /// <summary>
        /// Returns the choice of a priority, with its icon.
        /// </summary>
        /// <param name="priority">The priority.</param>
        /// <returns>The item, whose value is the name.</returns>
        public static ControlFormItemInputSelectionItem Item(Priority priority)
        {
            return new ControlFormItemInputSelectionItem(priority.Name)
            {
                Text = _ => priority.Name,
                Icon = _ => Icon(priority)
            };
        }

        /// <summary>
        /// Returns the icon of a priority: its own, else a flag.
        /// </summary>
        /// <param name="priority">The priority, or <see langword="null"/>.</param>
        /// <returns>The icon.</returns>
        public static IIcon Icon(Priority priority)
        {
            return priority?.Icon is { } icon ? icon : new IconFlag();
        }

        /// <summary>
        /// Returns the priority name a new issue starts with: the preset one if the class has
        /// it, else the middle one of its scale, so nobody is paged by default.
        /// </summary>
        /// <param name="priorities">The priorities of the class, highest first.</param>
        /// <param name="preset">The preset name, or <see langword="null"/>.</param>
        /// <returns>The name, or <see langword="null"/> when the class has no priority.</returns>
        public static string Default(IReadOnlyList<Priority> priorities, string preset)
        {
            if (priorities is null || priorities.Count == 0)
            {
                return null;
            }

            return priorities.FirstOrDefault(x => string.Equals(x.Name, preset, StringComparison.OrdinalIgnoreCase))?.Name
                ?? priorities[Math.Min(priorities.Count - 1, priorities.Count / 2)].Name;
        }
    }
}
