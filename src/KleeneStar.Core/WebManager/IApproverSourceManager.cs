using KleeneStar.Core.WebApproval;
using System.Collections.Generic;
using WebExpress.WebCore.WebComponent;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// The ways to determine an approver when an approval is requested
    /// (<see cref="IApproverSource"/>).
    /// </summary>
    public interface IApproverSourceManager : IComponentManager
    {
        /// <summary>
        /// Gets the sources ordered by <see cref="IApproverSource.Order"/>, then key.
        /// </summary>
        IEnumerable<IApproverSource> Sources { get; }

        /// <summary>
        /// Registers a source that is no type of a plugin (a test's stand-in). A source class of
        /// a plugin is found without this call.
        /// </summary>
        /// <param name="source">The source.</param>
        void Register(IApproverSource source);

        /// <summary>
        /// Removes a registered source.
        /// </summary>
        /// <param name="key">The key.</param>
        /// <returns><see langword="true"/> when a source was removed.</returns>
        bool Unregister(string key);

        /// <summary>
        /// Returns the source of a key, ignoring case and surrounding blanks.
        /// </summary>
        /// <param name="key">The key.</param>
        /// <returns>The source, or <see langword="null"/>.</returns>
        IApproverSource Get(string key);
    }
}
