using System;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;
using WebExpress.WebCore.WebStatusPage;

namespace KleeneStar.Core.WWW.Api._1_.HierarchyPaths
{
    /// <summary>
    /// Moves a hierarchy path one place up or down among the paths its owner keeps for the same
    /// view: the *Move up* and *Move down* entries of the menu of the managing list.
    /// </summary>
    [Title("Hierarchy path move")]
    public sealed class Move : IRestApi
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Move()
        {
        }

        /// <summary>
        /// Moves the path the <c>id</c> parameter names towards the start or the end, as the
        /// <c>direction</c> parameter (<c>up</c>, <c>down</c>) says. Only its owner arranges it.
        /// </summary>
        /// <param name="request">The request providing the id and the direction.</param>
        /// <returns>The response.</returns>
        [Method(RequestMethod.PUT)]
        public IResponse MovePath(IRequest request)
        {
            var identityId = CoreHub.SessionManager.GetCurrentIdentityId(request);

            if (identityId == Guid.Empty)
            {
                return new ResponseForbidden();
            }

            var direction = request?.GetParameter("direction")?.Value;
            var up = string.Equals(direction, "up", StringComparison.OrdinalIgnoreCase);

            if (!up && !string.Equals(direction, "down", StringComparison.OrdinalIgnoreCase))
            {
                return new ResponseBadRequest(new StatusMessage("The direction must be 'up' or 'down'."));
            }

            // the list names a path by its option id
            var pathId = global::KleeneStar.Model.Entities.HierarchyPath.ParseOptionId(request?.GetParameter("id")?.Value?.Trim());
            var path = pathId.HasValue
                ? CoreHub.HierarchyPathManager.GetHierarchyPath(pathId.Value)
                : null;

            // a path of somebody else is not told apart from one that does not exist
            if (path is null || path.OwnerId != identityId)
            {
                return new ResponseNotFound();
            }

            CoreHub.HierarchyPathManager.Move(path.Id, up);

            return new ResponseOK();
        }
    }
}
