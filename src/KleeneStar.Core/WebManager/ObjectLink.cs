using System;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// The two ends of a relation between objects that still holds, without the objects.
    /// </summary>
    /// <param name="SourceId">The id of the source object.</param>
    /// <param name="TargetId">The id of the target object.</param>
    /// <param name="TypeKey">The key of the relation type as stored, to be compared ignoring case.</param>
    public readonly record struct ObjectLink(Guid SourceId, Guid TargetId, string TypeKey);
}
