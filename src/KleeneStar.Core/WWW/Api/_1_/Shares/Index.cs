using KleeneStar.Core.WebPortal;
using KleeneStar.Core.WebRestApi;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;

namespace KleeneStar.Core.WWW.Api._1_.Shares
{
    /// <summary>
    /// Sets whom an object is shared with.
    /// </summary>
    [Title("kleenestar.core:object.share.title")]
    [Cache]
    public sealed class Index : IRestApi
    {
        /// <summary>
        /// Answers the load of the dialog's form, which is rendered with its values.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The empty form.</returns>
        [Method(RequestMethod.GET)]
        public IResponse Retrieve(IRequest request)
        {
            return JsonApi.EmptyForm();
        }

        /// <summary>
        /// Makes the named recipients the ones the object is shared with.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The outcome.</returns>
        [Method(RequestMethod.POST)]
        public IResponse Save(IRequest request)
        {
            var id = JsonApi.ParseId(request.GetParameter("object")?.Value);
            var @object = id is Guid objectId ? CoreHub.ObjectManager.GetObject(objectId) : null;

            if (@object is null)
            {
                return new ResponseNotFound();
            }

            if (!ContentAuthorization.MayWrite(@object, request))
            {
                return new ResponseForbidden();
            }

            var payload = JsonApi.Read<Dictionary<string, JsonElement>>(request) ?? [];
            var value = payload.TryGetValue("targets", out var element) ? PortalFields.Text(element) : null;
            var people = new HashSet<Guid>();
            var groups = new HashSet<Guid>();
            var organizations = new HashSet<Guid>();
            var known = CoreHub.OrganizationManager.GetOrganizations().Select(x => x.Id).ToHashSet();

            foreach (var entry in (value ?? string.Empty).Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                if (!ShareTarget.TryParse(entry, out var kind, out var target))
                {
                    continue;
                }

                if (kind == ShareTarget.PersonKind && CoreHub.IdentityManager.GetIdentity(target) is not null)
                {
                    people.Add(target);
                }
                else if (kind == ShareTarget.GroupKind && CoreHub.GroupManager.GetGroup(target) is not null
                    && target != Model.Entities.Group.AuthenticatedId && target != Model.Entities.Group.AnonymousId)
                {
                    groups.Add(target);
                }
                else if (kind == ShareTarget.OrganizationKind && known.Contains(target))
                {
                    organizations.Add(target);
                }
            }

            var shares = CoreHub.ShareManager.GetShares(@object.Id).Select(x => x.IdentityId).ToList();
            var audiences = CoreHub.ShareManager.GetAudienceShares().Where(x => x.ObjectId == @object.Id).ToList();

            foreach (var gone in shares.Where(x => !people.Contains(x)))
            {
                CoreHub.ShareManager.Remove(@object.Id, gone);
            }

            foreach (var added in people.Except(shares))
            {
                CoreHub.ShareManager.Add(@object.Id, added);
            }

            foreach (var audience in audiences.Where(x => x.GroupId is Guid g ? !groups.Contains(g) : !organizations.Contains(x.OrganizationId ?? Guid.Empty)))
            {
                CoreHub.ShareManager.RemoveAudience(@object.Id, audience.GroupId, audience.OrganizationId);
            }

            // adding what is there already changes nothing
            foreach (var group in groups)
            {
                CoreHub.ShareManager.AddAudience(@object.Id, group, null);
            }

            foreach (var organization in organizations)
            {
                CoreHub.ShareManager.AddAudience(@object.Id, null, organization);
            }

            return JsonApi.Json(new { id = @object.Id });
        }
    }
}
