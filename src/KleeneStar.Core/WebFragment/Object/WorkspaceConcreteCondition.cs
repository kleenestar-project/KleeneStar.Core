using WebExpress.WebCore.WebCondition;
using WebExpress.WebCore.WebMessage;

namespace KleeneStar.Core.WebFragment.Object
{
    /// <summary>
    /// Gates the lists of the objects sidebar (page tree, timeline, recent objects, class
    /// tree and the lists of add-on kinds): they appear only in a workspace that is not
    /// abstract. An abstract workspace is a base of other workspaces and holds no objects of
    /// its own, so a list of them has nothing to show.
    /// </summary>
    /// <remarks>
    /// The workspace comes from the route on the overviews and from the addressed object on
    /// the detail pages. A route that addresses no workspace fulfills the condition, so the
    /// condition hides nothing it cannot judge. Public, so add-ons gate their own lists the
    /// same way.
    /// </remarks>
    public sealed class WorkspaceConcreteCondition : ICondition
    {
        /// <summary>
        /// Determines whether the workspace addressed by the request is not abstract.
        /// </summary>
        /// <param name="request">The request the condition is evaluated for.</param>
        /// <returns>False for an abstract workspace, otherwise true.</returns>
        public bool Fulfillment(IRequest request)
        {
            return !ObjectKindScope.IsAbstract(request);
        }
    }
}
