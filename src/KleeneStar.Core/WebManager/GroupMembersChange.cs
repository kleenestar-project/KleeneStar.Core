using KleeneStar.Model.Entities;
using System.Collections.Generic;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// What a change of the members of a group did.
    /// </summary>
    /// <param name="Group">The group.</param>
    /// <param name="Added">The accounts that became members.</param>
    /// <param name="Removed">The accounts that are no longer members.</param>
    public sealed record GroupMembersChange(Group Group, IReadOnlyList<Identity> Added, IReadOnlyList<Identity> Removed);
}
