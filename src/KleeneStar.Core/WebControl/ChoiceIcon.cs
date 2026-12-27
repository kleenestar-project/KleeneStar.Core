using KleeneStar.Model.Entities;
using System;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WebControl
{
    /// <summary>
    /// The icons of the states and of the reach (the access modifier) of everything that is
    /// administered, of the field types and of the status categories. Selection fields, wizards, chips and table columns take them from here, so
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
                "active" or "enabled" or "approved" or "resolved" or "completed" or "succeeded" or "sent" or "processed" => new IconCircleCheck(),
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
                "skipped" or "ignored" => new IconForward(),
                "rolledback" => new IconArrowRotateLeft(),
                _ => null
            };
        }

        /// <summary>
        /// Returns the icon of a field type.
        /// </summary>
        /// <param name="type">The field type.</param>
        /// <returns>The icon, or null when the type is unknown.</returns>
        public static IIcon Type(FieldType type)
        {
            return type switch
            {
                FieldType.Text => new IconFont(),
                FieldType.Number => new IconHashtag(),
                FieldType.Date => new IconCalendarDay(),
                FieldType.Boolean => new IconToggleOn(),
                FieldType.Selection => new IconListUl(),
                FieldType.Reference => new IconLink(),
                FieldType.Workflow => new IconDiagramProject(),
                FieldType.Attachment => new IconPaperClip(),
                FieldType.User => new IconUser(),
                FieldType.Tag => new IconTag(),
                FieldType.Priority => new IconFlag(),
                FieldType.Multiline => new IconAlignLeft(),
                FieldType.RichText => new IconParagraph(),
                FieldType.Password => new IconKey(),
                FieldType.Color => new IconPalette(),
                FieldType.Rating => new IconStar(),
                FieldType.Slider => new IconSliders(),
                FieldType.Range => new IconLeftRight(),
                FieldType.Estimate => new IconScaleBalanced(),
                FieldType.TrafficLight => new IconTrafficLight(),
                FieldType.DateRange => new IconCalendar(),
                FieldType.Calendar => new IconCalendarDays(),
                FieldType.CalendarRange => new IconCalendarWeek(),
                FieldType.Avatar => new IconCircleUser(),
                FieldType.Choice => new IconTableColumns(),
                FieldType.Tile => new IconTableCellsLarge(),
                FieldType.Move => new IconRightLeft(),
                FieldType.Cascading => new IconSitemap(),
                FieldType.Radio => new IconCircleDot(),
                FieldType.CascadingReference => new IconShareNodes(),
                _ => null
            };
        }

        /// <summary>
        /// Returns the icon of a status category by its name.
        /// </summary>
        /// <param name="name">The name of the category, for example <c>Done</c>; the case is ignored.</param>
        /// <returns>The icon, or null when the name is no known category.</returns>
        public static IIcon Category(string name)
        {
            return name?.ToLowerInvariant() switch
            {
                "todo" => new IconCircle(),
                "inprogress" => new IconCirclePlay(),
                "waiting" => new IconHourglassHalf(),
                "done" => new IconCircleCheck(),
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
        /// Returns the icon of a value of an enumeration of states, access modifiers or field types.
        /// </summary>
        /// <typeparam name="T">The enumeration.</typeparam>
        /// <param name="value">The value.</param>
        /// <returns>The icon, or null when the enumeration is none of them or the value is unknown.</returns>
        public static IIcon Of<T>(T value)
            where T : struct, Enum
        {
            if (value is FieldType fieldType)
            {
                return Type(fieldType);
            }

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
