using KleeneStar.Core.WebPermission;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebMessage;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// Serves whom a permission dialog can grant a policy to: groups, organizations and accounts.
    /// </summary>
    /// <remarks>
    /// The entries are the same everywhere — none is owned by a resource — so every dialog
    /// takes this list. A resource only needs its own endpoint so its dialog has an address of its
    /// own to ask, which keeps the route next to the rest of that resource's api. The directory
    /// names every account, so it is served to signed-in callers only.
    /// </remarks>
    public abstract class RestApiPermissionGroupsAll : RestApiPermissionGroups
    {
        /// <summary>
        /// Returns what can be granted a policy, each kind under its heading and by name.
        /// </summary>
        /// <param name="request">The request that provides the operational context.</param>
        /// <returns>The groups, the organizations and the accounts; empty for nobody.</returns>
        protected override IEnumerable<RestApiPermissionGroup> RetrieveGroups(IRequest request)
        {
            if (CoreHub.SessionManager.GetCurrentIdentityId(request) == Guid.Empty)
            {
                return [];
            }

            return [.. GrantHolderDirectory.List(term: null, anonymous: true, except: Guid.Empty)
                .Select(x => new RestApiPermissionGroup()
                {
                    Id = x.Holder.Id.ToString(),
                    Name = x.Holder.Name,
                    Icon = x.Icon,
                    Image = x.Image,
                    Group = I18N.Translate(request, x.Heading)
                })];
        }
    }
}
