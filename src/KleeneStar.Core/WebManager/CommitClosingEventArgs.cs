using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// What a commit is about to record, told before it is written.
    /// </summary>
    /// <param name="objectId">The object the commit belongs to.</param>
    /// <param name="type">The action the commit records.</param>
    /// <param name="changes">The changes collected so far.</param>
    public sealed class CommitClosingEventArgs(Guid objectId, CommitType type, IReadOnlyList<Change> changes) : EventArgs
    {
        /// <summary>
        /// Gets the object the commit belongs to.
        /// </summary>
        public Guid ObjectId { get; } = objectId;

        /// <summary>
        /// Gets the action the commit records.
        /// </summary>
        public CommitType Type { get; } = type;

        /// <summary>
        /// Gets the changes collected so far.
        /// </summary>
        public IReadOnlyList<Change> Changes { get; } = changes;
    }
}
