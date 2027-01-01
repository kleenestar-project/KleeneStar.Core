using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebUri;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Mail;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebPortal
{
    /// <summary>
    /// Tells people that an object was shared with them: in the notification center, and by
    /// e-mail where whoever shares asks for it.
    /// </summary>
    /// <remarks>
    /// A share is an invitation, not a grant: neither the notification nor the mail opens the
    /// object to anybody who may not read it. The mail therefore holds the title, the message of
    /// whoever shares and the link, never the content; and of an object with a security level the
    /// key alone goes to an address that is not known to be cleared for it.
    /// </remarks>
    public static class ObjectShareNotices
    {
        /// <summary>
        /// The number of people one share writes to at most.
        /// </summary>
        public const int MaxRecipients = 100;

        /// <summary>
        /// The length of the comment at most, which is what the message of a notification holds.
        /// </summary>
        public const int MaxMessage = 500;

        private const string Title = "kleenestar.core:notification.share.title";
        private const string Received = "kleenestar.core:notification.share.received";

        private static readonly char[] _separators = [',', ';', ' ', '\t', '\r', '\n'];

        /// <summary>
        /// Gets whether a share can be sent by e-mail: a mail plugin with a configured server is
        /// active.
        /// </summary>
        public static bool CanMail => CoreHub.NotificationMailManager.IsAvailable;

        /// <summary>
        /// Reads the addresses somebody typed, separated by commas, semicolons or white space.
        /// </summary>
        /// <param name="value">The text.</param>
        /// <param name="invalid">The first entry that is no address, or null.</param>
        /// <returns>The addresses, each once.</returns>
        public static IReadOnlyList<string> ParseAddresses(string value, out string invalid)
        {
            var entries = (value ?? string.Empty).Split(_separators, StringSplitOptions.RemoveEmptyEntries);

            invalid = entries.FirstOrDefault(x => !IsAddress(x));

            return [.. entries.Where(IsAddress).Distinct(StringComparer.OrdinalIgnoreCase)];
        }

        /// <summary>
        /// Returns the active accounts a share reaches: the people themselves, the members of the
        /// groups and those of the organizations.
        /// </summary>
        /// <param name="people">The accounts.</param>
        /// <param name="groups">The groups.</param>
        /// <param name="organizations">The organizations.</param>
        /// <returns>The accounts, each once.</returns>
        public static IReadOnlyList<Identity> AccountsOf(IEnumerable<Guid> people, IEnumerable<Guid> groups, IEnumerable<Guid> organizations)
        {
            var ids = people.ToHashSet();
            var circles = organizations.ToHashSet();
            var teams = groups.ToHashSet();

            foreach (var organization in CoreHub.OrganizationManager.GetOrganizations().Where(x => circles.Contains(x.Id)))
            {
                ids.UnionWith(CoreHub.OrganizationManager.MembersOf(organization));
            }

            if (ids.Count == 0 && teams.Count == 0)
            {
                return [];
            }

            return
            [
                .. CoreHub.IdentityManager.GetIdentities(new Query<Identity>())
                    .Where(x => x.State == IdentityState.Active)
                    .Where(x => ids.Contains(x.Id)
                        || (x.GroupMemberships ?? []).Any(m => m.Group is { State: GroupState.Active } && teams.Contains(m.Group.Id)))
            ];
        }

        /// <summary>
        /// Puts the share into the notification centers of the accounts that may read the object.
        /// </summary>
        /// <param name="object">The object.</param>
        /// <param name="senderId">The account that shares.</param>
        /// <param name="accounts">The accounts.</param>
        /// <param name="message">What whoever shares adds, or null.</param>
        /// <param name="mailed">Whether they are written to as well, so that their own e-mail
        /// notification does not repeat it.</param>
        /// <param name="place">Where the object is read, or null for its page in KleeneStar.</param>
        public static void Notify(ObjectEntity @object, Guid senderId, IEnumerable<Identity> accounts, string message, bool mailed, SharePlace place = null)
        {
            var subject = NotificationSubject.Describe(@object);
            var text = string.IsNullOrWhiteSpace(message) ? Received : message.Trim();

            foreach (var account in accounts)
            {
                if (!MayRead(@object, account.Id, place))
                {
                    continue;
                }

                // the notification center addresses the identity acting on the call chain
                using var addressed = CoreHub.SessionManager.BeginIdentity(account.Id);

                (CoreHub.NotificationCenterManager as NotificationCenterManager)?.Record
                (
                    Title,
                    text,
                    place?.Label ?? subject?.Label,
                    place?.Address ?? subject?.TargetUri,
                    subject?.IconUri,
                    out _,
                    mail: !mailed,
                    actorId: senderId
                );
            }
        }

        /// <summary>
        /// Returns what a notification announces where the comment of a share has no place: the
        /// message, or for a share with a comment that something was shared.
        /// </summary>
        /// <param name="notification">The notification.</param>
        /// <returns>The i18n key or text.</returns>
        public static string AnnouncementOf(UserNotification notification)
        {
            // what the sharer's own actions announce carries a key under the same title
            return notification.TitleKey == Title && !notification.MessageKey.StartsWith("kleenestar.core:notification.share.", StringComparison.Ordinal)
                ? Received
                : notification.MessageKey;
        }

        /// <summary>
        /// Sends the share by e-mail, one mail per recipient, so that nobody reads the addresses
        /// of the others.
        /// </summary>
        /// <param name="object">The object.</param>
        /// <param name="senderId">The account that shares.</param>
        /// <param name="accounts">The accounts; one without an address is left out.</param>
        /// <param name="addresses">Further addresses.</param>
        /// <param name="message">What whoever shares adds, or null.</param>
        /// <param name="request">The request, whose origin and language stand in where neither the
        /// configuration nor the recipient names one.</param>
        /// <param name="place">Where the object is read, or null for its page in KleeneStar.</param>
        /// <returns>The number of mails handed over.</returns>
        public static int Mail(ObjectEntity @object, Guid senderId, IEnumerable<Identity> accounts, IEnumerable<string> addresses, string message, IRequest request, SharePlace place = null)
        {
            var sender = CoreHub.IdentityManager.GetIdentity(senderId)?.Name ?? "KleeneStar";
            var link = PublicAddress.Anchor(place?.Address ?? NotificationSubject.Describe(@object)?.TargetUri, request);
            var fallback = request?.Culture ?? CultureInfo.CurrentCulture;
            var share = Guid.NewGuid();
            var written = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void Send(string address, CultureInfo culture, string label)
            {
                if (!written.Add(address))
                {
                    return;
                }

                var parts = new[]
                {
                    string.Format(culture, I18N.Translate(culture, "kleenestar.core:object.share.mail.text"), sender, label),
                    message?.Trim(),
                    link
                };

                CoreHub.NotificationMailManager.Send
                (
                    $"kleenestar-share-{share:N}-{written.Count}",
                    address,
                    // the key in the subject lets a reply by mail find the object again
                    string.Format(culture, I18N.Translate(culture, "kleenestar.core:object.share.mail.subject"), sender, label == @object.Key ? $"[{label}]" : $"{label} [{@object.Key}]"),
                    string.Join("\n\n", parts.Where(x => !string.IsNullOrWhiteSpace(x)))
                );
            }

            foreach (var account in accounts.Where(HasAddress))
            {
                var culture = UiLanguage.FromCode(account.Language) is { } language
                    ? CultureInfo.GetCultureInfo(language.Code)
                    : fallback;

                Send(account.Email.Trim(), culture, TitleFor(@object, account.Id, place));
            }

            foreach (var address in addresses)
            {
                Send(address, fallback, TitleFor(@object, null));
            }

            return written.Count;
        }

        /// <summary>
        /// Returns what a mail calls the object: its title, or the key alone when the object has
        /// a security level the recipient is not known to be cleared for.
        /// </summary>
        /// <param name="object">The object.</param>
        /// <param name="identityId">The account written to, or null for an address.</param>
        /// <param name="place">Where the object is read, or null for its page in KleeneStar.</param>
        /// <returns>The title.</returns>
        public static string TitleFor(ObjectEntity @object, Guid? identityId, SharePlace place = null)
        {
            var known = @object.SecurityLevelId is null || (identityId is Guid id && MayRead(@object, id, place));

            return known && !string.IsNullOrWhiteSpace(@object.Summary) ? @object.Summary : @object.Key;
        }

        /// <summary>
        /// Determines whether an account can be written to.
        /// </summary>
        /// <param name="account">The account.</param>
        /// <returns><see langword="true"/> when it names an address.</returns>
        public static bool HasAddress(Identity account)
        {
            return IsAddress(account?.Email?.Trim());
        }

        // asked as the account itself, so its grants and its clearance both count
        private static bool MayRead(ObjectEntity @object, Guid identityId, SharePlace place)
        {
            if (place is not null)
            {
                return place.MayRead(identityId);
            }

            using var acting = CoreHub.SessionManager.BeginIdentity(identityId);

            return CoreHub.ObjectManager.GetObject(@object.Id) is not null;
        }

        // the bare address of one mailbox: a display name or a second address is refused
        private static bool IsAddress(string value)
        {
            return value is { Length: > 2 and <= 320 }
                && !value.Any(x => char.IsControl(x) || char.IsWhiteSpace(x) || x is ',' or ';' or '<' or '>' or '"')
                && MailAddress.TryCreate(value, out var address)
                && string.Equals(address.Address, value, StringComparison.OrdinalIgnoreCase)
                && address.Host.Contains('.');
        }
    }
}
