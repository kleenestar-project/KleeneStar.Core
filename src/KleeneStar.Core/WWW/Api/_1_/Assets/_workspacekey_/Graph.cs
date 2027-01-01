using KleeneStar.Core.WebRestApi;
using System.Collections.Generic;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;

namespace KleeneStar.Core.WWW.Api._1_.Assets._workspacekey_
{
    /// <summary>
    /// Graph endpoint of the asset overview (<c>/api/1/assets/{workspacekey}/graph</c>): the
    /// assets of the workspace and what connects them. The graph itself is built by
    /// <see cref="ObjectGraphProjection"/>; this endpoint decides which assets it starts from.
    /// </summary>
    [Title("kleenestar.core:object.view.graph.title")]
    [Cache]
    public sealed class Graph : RestApiGraph
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Graph()
        {
        }

        /// <summary>
        /// Answers the graph, narrowed by the search term and the quickfilter chips of the
        /// tab. What they select is drawn together with everything directly connected to it.
        /// </summary>
        /// <param name="request">The incoming request.</param>
        /// <returns>The response carrying the nodes and the edges.</returns>
        [Method(RequestMethod.GET)]
        public override IResponse Retrieve(IRequest request)
        {
            return ObjectGraphProjection.Build
            (
                request,
                Model.Entities.ObjectKind.Asset,
                objects => ObjectKindBoardFilter.Apply(objects, request, KanbanQuickfilter.ViewKey)
            )
                .ToResponse();
        }
    }
}
