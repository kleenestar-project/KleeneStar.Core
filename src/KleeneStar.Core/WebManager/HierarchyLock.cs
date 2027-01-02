using System;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// Serializes the changes of one workspace's object hierarchy, so the check a move is
    /// validated against and the write that carries it out see the same tree.
    /// </summary>
    /// <remarks>
    /// Without it two moves - A into B and B into A - each pass the cycle check against the
    /// tree before the other one and together persist a cycle. The lock is taken per
    /// workspace, because a parent never lies outside its child's workspace: moves in different
    /// workspaces never wait for each other.
    /// <para>
    /// It is a <see cref="NamedLock"/>, <c>kleenestar.core.hierarchy:{workspace}</c>, and holds
    /// across the replicas of a cluster as well.
    /// </para>
    /// <para>
    /// The lock is re-entrant on the thread that holds it, so an operation that moves several
    /// objects may hold it around calls that take it again.
    /// </para>
    /// </remarks>
    public static class HierarchyLock
    {
        /// <summary>
        /// The prefix of the cluster lock name; the workspace id follows it.
        /// </summary>
        public const string LockPrefix = "kleenestar.core.hierarchy:";

        /// <summary>
        /// How long the cluster lock holds when the instance holding it dies without releasing it.
        /// </summary>
        public static readonly TimeSpan LockLifetime = TimeSpan.FromMinutes(1);

        /// <summary>
        /// How long a move waits for another move of the same workspace before it gives up.
        /// </summary>
        public static readonly TimeSpan LockTimeout = TimeSpan.FromSeconds(30);

        /// <summary>
        /// Takes the hierarchy lock of the supplied workspace and returns the handle that
        /// releases it.
        /// </summary>
        /// <param name="workspaceId">The workspace whose hierarchy is about to change.</param>
        /// <returns>The handle; dispose it to release the lock.</returns>
        /// <exception cref="HierarchyConflictException">
        /// Another move of the workspace held the lock past <see cref="LockTimeout"/>.
        /// </exception>
        public static IDisposable Enter(Guid workspaceId)
        {
            return NamedLock.Enter(LockPrefix + workspaceId.ToString("N"), LockLifetime, LockTimeout, Busy);
        }

        /// <summary>
        /// Creates the conflict raised when the lock could not be taken in time.
        /// </summary>
        /// <returns>The exception.</returns>
        private static HierarchyConflictException Busy()
        {
            return new HierarchyConflictException("Another change of this workspace's hierarchy is in progress; try again.");
        }
    }
}
