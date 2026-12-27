using KleeneStar.Core.WebDataImport;
using System.Collections.Generic;
using WebExpress.WebCore.WebComponent;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// The catalog of the sources the imports of the workspaces read from.
    /// </summary>
    public interface IImportSourceManager : IComponentManager
    {
        /// <summary>Gets the sources in their order.</summary>
        IEnumerable<IImportSource> Sources { get; }

        /// <summary>
        /// Adds a source that is no type of a plugin.
        /// </summary>
        /// <param name="source">The source.</param>
        void Register(IImportSource source);

        /// <summary>
        /// Returns a source.
        /// </summary>
        /// <param name="key">The key.</param>
        /// <returns>The source, or null.</returns>
        IImportSource Get(string key);
    }
}
