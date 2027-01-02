using KleeneStar.Core.WebPortal;
using System.Collections.Generic;
using WebExpress.WebCore.WebComponent;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// Collects what plugins tell a requester about their request.
    /// </summary>
    public interface IRequestDetailManager : IComponentManager
    {
        /// <summary>
        /// Returns the sections of every source. One that fails is logged and left out.
        /// </summary>
        /// <param name="request">The object behind the request.</param>
        /// <returns>The sections in the order of their sources.</returns>
        IReadOnlyList<RequestDetailSection> Read(ObjectEntity request);

        /// <summary>
        /// Adds a source that is no discovered type.
        /// </summary>
        /// <param name="source">The source.</param>
        void Register(IRequestDetailSource source);

        /// <summary>
        /// Removes a source.
        /// </summary>
        /// <param name="key">The key of the source.</param>
        /// <returns><see langword="true"/> when it was known.</returns>
        bool Unregister(string key);
    }
}
