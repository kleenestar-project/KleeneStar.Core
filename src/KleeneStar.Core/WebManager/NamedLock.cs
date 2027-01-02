using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// A lock known by its name: what was checked while it is held still holds when it is
    /// written (<see cref="HierarchyLock"/>, <see cref="UniqueValueLock"/>).
    /// </summary>
    /// <remarks>
    /// It is two locks in one. A process-local monitor serializes the threads of this instance
    /// and costs nothing measurable. When the server runs clustered
    /// (<see cref="WebExpress.WebCore.WebCluster.IClusterManager.IsClustered"/>), the cluster
    /// lock of the same name is taken in addition, so replicas sharing the database serialize as
    /// well - cluster-wide only with a shared state path, the same caveat the database startup
    /// lock carries. The lock is re-entrant on the thread that holds it.
    /// </remarks>
    internal static class NamedLock
    {
        private static readonly ConcurrentDictionary<string, object> _gates = new(StringComparer.Ordinal);

        [ThreadStatic]
        private static Dictionary<string, int> _held;

        /// <summary>
        /// Takes a lock and returns the handle that releases it.
        /// </summary>
        /// <param name="name">The name of the lock.</param>
        /// <param name="lifetime">How long the cluster lock holds when the instance holding it
        /// dies without releasing it.</param>
        /// <param name="timeout">How long to wait for whoever holds it.</param>
        /// <param name="busy">Creates what is thrown when the wait was in vain.</param>
        /// <returns>The handle; dispose it to release the lock.</returns>
        public static IDisposable Enter(string name, TimeSpan lifetime, TimeSpan timeout, Func<Exception> busy)
        {
            // the handles keep this thread's table: the lock is released where it was taken
            var held = _held ??= [];

            if (held.TryGetValue(name, out var depth))
            {
                // re-entered on the holding thread: the outer handle releases
                held[name] = depth + 1;

                return new Release(() => held[name]--);
            }

            var gate = _gates.GetOrAdd(name, _ => new object());

            if (!Monitor.TryEnter(gate, timeout))
            {
                throw busy();
            }

            IDisposable cluster = null;

            try
            {
                if (CoreHub.ComponentHub?.ClusterManager is { IsClustered: true } manager)
                {
                    cluster = manager.Lock(name, lifetime, timeout) ?? throw busy();
                }
            }
            catch
            {
                Monitor.Exit(gate);

                throw;
            }

            held[name] = 1;

            return new Release(() =>
            {
                if (--held[name] > 0)
                {
                    return;
                }

                held.Remove(name);

                try
                {
                    cluster?.Dispose();
                }
                finally
                {
                    Monitor.Exit(gate);
                }
            });
        }

        /// <summary>
        /// Runs an action once, when disposed.
        /// </summary>
        /// <param name="action">The action to run.</param>
        private sealed class Release(Action action) : IDisposable
        {
            private Action _action = action;

            /// <summary>
            /// Runs the action the first time it is called.
            /// </summary>
            public void Dispose()
            {
                Interlocked.Exchange(ref _action, null)?.Invoke();
            }
        }
    }
}
