using System;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WebControl
{
    /// <summary>
    /// The icons of the states and of the reach (the access modifier) of everything that is
    /// administered. Selection fields, wizards, chips and table columns take them from here, so
    /// that a value carries the same picture wherever it stands.
    /// </summary>
    public static class ChoiceIcon
    {
        /// <summary>
        /// Returns the icon of a state by its name.
        /// </summary>
        /// <param name="name">The name of the state, for example <c>active</c>; the case is ignored.</param>
        /// <returns>The icon, or null when the name is no known state.</returns>
        public static IIcon State(string name)
        {
            return name?.ToLowerInvariant() switch
            {
                "active" or "enabled" or "approved" or "resolved" or "completed" or "succeeded" or "sent" => new IconCircleCheck(),
                "disabled" or "inactive" or "waitingonrequester" => new IconCirclePause(),
                "archived" => new IconArchiveBox(),
                "locked" or "closed" => new IconLock(),
                "deleted" => new IconTrash(),
                "hidden" => new IconEyeSlash(),
                "draft" or "edited" => new IconPen(),
                "expired" or "planned" => new IconClock(),
                "pending" => new IconHourglassHalf(),
                "revoked" or "cancelled" or "quarantined" => new IconBan(),
                "rejected" => new IconCircleXmark(),
                "open" => new IconCircleDot(),
                "inprogress" or "running" => new IconCirclePlay(),
                "failed" => new IconTriangleExclamation(),
                "skipped" => new IconForward(),
                "rolledback" => new IconArrowRotateLeft(),
                _ => null
            };
        }

        /// <summary>
        /// Returns the icon of the reach of a workspace, a class, a field, a rule or a policy.
        /// </summary>
        /// <returns>The icon.</returns>
        public static IIcon Modifier()
        {
            return new IconAccessModifier();
        }

        /// <summary>
        /// Returns the icon of a value of an enumeration of states or access modifiers.
        /// </summary>
        /// <typeparam name="T">The enumeration.</typeparam>
        /// <param name="value">The value.</param>
        /// <returns>The icon, or null when the enumeration is neither or the state is unknown.</returns>
        public static IIcon Of<T>(T value)
            where T : struct, Enum
        {
            var type = typeof(T).Name;

            if (type.EndsWith("AccessModifier", StringComparison.Ordinal))
            {
                return Modifier();
            }

            return type.EndsWith("State", StringComparison.Ordinal) ? State(value.ToString()) : null;
        }

        /// <summary>
        /// Returns the CSS class of the icon of a value, as the items of a selection carry it.
        /// </summary>
        /// <typeparam name="T">The enumeration.</typeparam>
        /// <param name="value">The value.</param>
        /// <returns>The CSS class, or null when the value has no icon.</returns>
        public static string ClassOf<T>(T value)
            where T : struct, Enum
        {
            return ClassOf(Of(value));
        }

        /// <summary>
        /// Returns the CSS class of an icon.
        /// </summary>
        /// <param name="icon">The icon, or null.</param>
        /// <returns>The CSS class, or null without an icon.</returns>
        public static string ClassOf(IIcon icon)
        {
            return (icon as Icon)?.Class;
        }
    }
}
