using System;
using System.Threading;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// Marks the writes a workspace sets itself up with: its home page and the opening post of
    /// its template.
    /// </summary>
    /// <remarks>
    /// An abstract workspace holds no objects of its own (<see cref="ObjectManager.Add"/> refuses
    /// them), but the documents the workspace itself is presented by are written into it all the
    /// same. They are written inside this scope, which is the only exemption. The scope nests
    /// and flows with the execution context.
    /// </remarks>
    internal static class WorkspaceSetup
    {
        private static readonly AsyncLocal<int> _depth = new();

        /// <summary>
        /// Returns whether a setup scope is open.
        /// </summary>
        public static bool Active => _depth.Value > 0;

        /// <summary>
        /// Opens a setup scope; dispose it to close it.
        /// </summary>
        /// <returns>The scope.</returns>
        public static IDisposable Begin()
        {
            _depth.Value++;

            return new Scope();
        }

        /// <summary>
        /// The scope handed out by <see cref="Begin"/>. Closing it decrements the depth once,
        /// however often it is disposed.
        /// </summary>
        private sealed class Scope : IDisposable
        {
            private bool _closed;

            /// <summary>
            /// Closes the scope.
            /// </summary>
            public void Dispose()
            {
                if (_closed)
                {
                    return;
                }

                _closed = true;

                _depth.Value = Math.Max(0, _depth.Value - 1);
            }
        }
    }
}
