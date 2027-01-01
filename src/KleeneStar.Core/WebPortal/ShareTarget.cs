using System;

namespace KleeneStar.Core.WebPortal
{
    /// <summary>
    /// Something a request can be shared with: an account, a group or an organization. The
    /// identifier carries the kind, so one selection offers all three.
    /// </summary>
    /// <param name="Id">The kind and the identifier, such as <c>g:{guid}</c>.</param>
    /// <param name="Name">The name.</param>
    public sealed record ShareTarget(string Id, string Name)
    {
        /// <summary>
        /// The kind of an account.
        /// </summary>
        public const char PersonKind = 'p';

        /// <summary>
        /// The kind of a group.
        /// </summary>
        public const char GroupKind = 'g';

        /// <summary>
        /// The kind of an organization.
        /// </summary>
        public const char OrganizationKind = 'o';

        /// <summary>
        /// Names an account.
        /// </summary>
        /// <param name="id">The account.</param>
        /// <returns>The identifier of the target.</returns>
        public static string Person(Guid id) => $"{PersonKind}:{id}";

        /// <summary>
        /// Names a group.
        /// </summary>
        /// <param name="id">The group.</param>
        /// <returns>The identifier of the target.</returns>
        public static string Group(Guid id) => $"{GroupKind}:{id}";

        /// <summary>
        /// Names an organization.
        /// </summary>
        /// <param name="id">The organization.</param>
        /// <returns>The identifier of the target.</returns>
        public static string Organization(Guid id) => $"{OrganizationKind}:{id}";

        /// <summary>
        /// Splits the identifier of a target.
        /// </summary>
        /// <param name="value">The identifier.</param>
        /// <param name="kind">The kind.</param>
        /// <param name="id">The identifier of what is named.</param>
        /// <returns>False when the value names no target.</returns>
        public static bool TryParse(string value, out char kind, out Guid id)
        {
            kind = default;
            id = Guid.Empty;

            if (value is not { Length: > 2 } || value[1] != ':' || value[0] is not (PersonKind or GroupKind or OrganizationKind))
            {
                return false;
            }

            kind = value[0];

            return Guid.TryParse(value.AsSpan(2), out id);
        }
    }
}
