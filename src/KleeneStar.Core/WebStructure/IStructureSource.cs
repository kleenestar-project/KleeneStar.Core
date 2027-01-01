using KleeneStar.Model.Entities;
using System.Collections.Generic;
using WebExpress.WebCore.WebMessage;

namespace KleeneStar.Core.WebStructure
{
    /// <summary>
    /// A part of a workspace's configuration a plugin lets others read, such as its
    /// automations. The core does not know what the plugins configure; a reader of the
    /// structure (the MCP server) collects the sources.
    /// </summary>
    /// <remarks>
    /// Items are the <c>public sealed</c> classes implementing the contract with a public
    /// parameterless constructor. A source reads only and never answers a secret.
    /// </remarks>
    public interface IStructureSource
    {
        /// <summary>
        /// Gets the key the source is asked by, in lower case ("automations").
        /// </summary>
        string Key { get; }

        /// <summary>
        /// Gets what the source answers, in one English sentence.
        /// </summary>
        string Description { get; }

        /// <summary>
        /// Reads the configuration of a workspace.
        /// </summary>
        /// <param name="workspace">The workspace, which the caller may read.</param>
        /// <param name="request">The request, for the caller.</param>
        /// <returns>The entries, or <see langword="null"/> when the caller may not read them.</returns>
        IReadOnlyList<object> Read(Workspace workspace, IRequest request);
    }
}
