using KleeneStar.Core.WebPortal;
using KleeneStar.Core.WebAttribute;
using KleeneStar.Core.WebRestApi;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;

namespace KleeneStar.Core.WWW.Api._1_.Shares
{
    /// <summary>
    /// Sets whom an object is shared with, tells the people it is newly shared with, and sends it
    /// by e-mail where that is asked for.
    /// </summary>
    [Title("kleenestar.core:object.share.title")]
    [Cache]
    [WriteScope(Model.Entities.AccessTokenScope.WriteTickets)]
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

            if (!ContentAuthorization.MayShare(@object, request))
            {
                return new ResponseForbidden();
            }

            var payload = JsonApi.Read<Dictionary<string, JsonElement>>(request) ?? [];
            var value = Text(payload, "targets");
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

            var senderId = CoreHub.SessionManager.GetCurrentIdentityId(request);
            var addresses = ObjectShareNotices.ParseAddresses(Text(payload, "addresses"), out var invalid);
            var message = Text(payload, "message")?.Trim();
            var toAll = string.Equals(Text(payload, "mail"), "true", StringComparison.OrdinalIgnoreCase);
            var mailing = toAll || addresses.Count > 0 || invalid is not null;
            var written = toAll
                ? ObjectShareNotices.AccountsOf(people, groups, organizations)
                    .Where(x => x.Id != senderId && ObjectShareNotices.HasAddress(x))
                    .ToList()
                : [];

            var named = people.Count + groups.Count + organizations.Count + addresses.Count > 0;

            // nothing is shared before the comment and the mail are known to be possible
            if ((CommentRefusal(message, named) ?? (mailing ? MailRefusal(invalid, written.Count + addresses.Count) : null)) is { } refusal)
            {
                return JsonApi.Refuse(string.Format(I18N.Translate(request, "kleenestar.core:object.share." + refusal), invalid, ObjectShareNotices.MaxRecipients, ObjectShareNotices.MaxMessage));
            }

            var shares = CoreHub.ShareManager.GetShares(@object.Id).Select(x => x.IdentityId).ToList();
            var audiences = CoreHub.ShareManager.GetAudienceShares().Where(x => x.ObjectId == @object.Id).ToList();

            foreach (var gone in shares.Where(x => !people.Contains(x)))
            {
                CoreHub.ShareManager.Remove(@object.Id, gone);
            }

            foreach (var person in people.Except(shares))
            {
                CoreHub.ShareManager.Add(@object.Id, person);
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

            // a comment is meant for everybody named, a share without one for whom it newly reaches
            var told = !string.IsNullOrEmpty(message) ? ObjectShareNotices.AccountsOf(people, groups, organizations) : ObjectShareNotices.AccountsOf
            (
                people.Except(shares),
                groups.Except(audiences.Where(x => x.GroupId is not null).Select(x => x.GroupId.Value)),
                organizations.Except(audiences.Where(x => x.OrganizationId is not null).Select(x => x.OrganizationId.Value))
            );
            var recipients = told.Where(x => x.Id != senderId).ToList();
            var writtenIds = written.Select(x => x.Id).ToHashSet();

            ObjectShareNotices.Notify(@object, senderId, recipients.Where(x => writtenIds.Contains(x.Id)), message, mailed: true);
            ObjectShareNotices.Notify(@object, senderId, recipients.Where(x => !writtenIds.Contains(x.Id)), message, mailed: false);

            if (mailing)
            {
                ObjectShareNotices.Mail(@object, senderId, written, addresses, message, request);
                CoreHub.AddNotification("kleenestar.core:notification.share.title", "kleenestar.core:notification.share.mailed", @object);
            }

            return JsonApi.Json(new { id = @object.Id });
        }

        /// <summary>
        /// Names what stands against the comment.
        /// </summary>
        /// <param name="message">The comment, or null.</param>
        /// <param name="named">Whether anybody is named who could read it.</param>
        /// <returns>The end of the i18n key of the refusal, or null.</returns>
        private static string CommentRefusal(string message, bool named)
        {
            return string.IsNullOrEmpty(message) ? null
                : !named ? "message.nobody"
                : message.Length > ObjectShareNotices.MaxMessage ? "message.toolong"
                : null;
        }

        /// <summary>
        /// Names what stands against sending the share by e-mail.
        /// </summary>
        /// <param name="invalid">An entry that is no address, or null.</param>
        /// <param name="recipients">The number of recipients.</param>
        /// <returns>The end of the i18n key of the refusal, or null.</returns>
        private static string MailRefusal(string invalid, int recipients)
        {
            return !ObjectShareNotices.CanMail ? "mail.off"
                : invalid is not null ? "addresses.invalid"
                : recipients == 0 ? "mail.nobody"
                : recipients > ObjectShareNotices.MaxRecipients ? "mail.toomany"
                : null;
        }

        /// <summary>
        /// Reads a field of the form.
        /// </summary>
        /// <param name="payload">The form.</param>
        /// <param name="name">The name of the field.</param>
        /// <returns>The text, or null.</returns>
        private static string Text(Dictionary<string, JsonElement> payload, string name)
        {
            return payload.TryGetValue(name, out var element) ? PortalFields.Text(element) : null;
        }
    }
}
