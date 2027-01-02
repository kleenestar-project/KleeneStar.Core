using System;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// Serializes the writes of objects whose class has unique fields, so two of them saved at
    /// once cannot both find a value free and both take it.
    /// </summary>
    /// <remarks>
    /// It is one lock for the whole installation: a unique field is shared by the classes that
    /// inherit it, and a write holds it for the moment between the check and the commit only.
    /// Classes without a unique field never take it (<see cref="ObjectWriteRules.HoldUnique(Guid)"/>).
    /// <para>
    /// Whoever needs the <see cref="HierarchyLock"/> as well takes this one first. The other
    /// order would let a move that saves a unique value and a transfer wait for each other.
    /// </para>
    /// </remarks>
    internal static class UniqueValueLock
    {
        /// <summary>
        /// The name of the lock.
        /// </summary>
        public const string LockName = "kleenestar.core.unique";

        /// <summary>
        /// How long the cluster lock holds when the instance holding it dies without releasing it.
        /// </summary>
        public static readonly TimeSpan LockLifetime = TimeSpan.FromMinutes(1);

        /// <summary>
        /// How long a write waits for another one before it gives up.
        /// </summary>
        public static readonly TimeSpan LockTimeout = TimeSpan.FromSeconds(30);

        /// <summary>
        /// Takes the lock and returns the handle that releases it.
        /// </summary>
        /// <returns>The handle; dispose it once the commit is written.</returns>
        /// <exception cref="TimeoutException">Another write held the lock past <see cref="LockTimeout"/>.</exception>
        public static IDisposable Enter()
        {
            return NamedLock.Enter(LockName, LockLifetime, LockTimeout, () => new TimeoutException("Another object with a unique value is being saved; try again."));
        }
    }
}
