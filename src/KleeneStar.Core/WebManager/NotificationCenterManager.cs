using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Threading.Tasks;
using WebExpress.WebApp.WebMessageQueue;
using WebExpress.WebCore;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebComponent;
using WebExpress.WebCore.WebMessage;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// Delivers notifications to the channels selected by the recipient.
    /// </summary>
    /// <remarks>
    /// Only entries saved in the notification center trigger an update of the recipient's bell and table.
    /// </remarks>
    public sealed class NotificationCenterManager : INotificationCenterManager
    {
        private readonly IComponentHub _componentHub;
        private readonly IHttpServerContext _httpServerContext;

        /// <summary>
        /// An event that fires when a notification is recorded.
        /// </summary>
        public event EventHandler<UserNotification> NotificationRecorded;

        /// <summary>
        /// An event that fires when notifications are marked as seen or removed.
        /// </summary>
        public event EventHandler<Guid> NotificationsChanged;

        /// <summary>
        /// Initializes a new instance of the class. Invoked by WebExpress via reflection.
        /// </summary>
        /// <param name="componentHub">The component hub.</param>
        /// <param name="httpServerContext">The reference to the context of the host.</param>
        [SuppressMessage("CodeQuality", "IDE0051:Remove unused private members", Justification = "Used via Reflection.")]
        private NotificationCenterManager(IComponentHub componentHub, IHttpServerContext httpServerContext)
        {
            _componentHub = componentHub;
            _httpServerContext = httpServerContext;
        }

        /// <summary>
        /// Records a notification for the identity the current request is served for.
        /// </summary>
        /// <remarks>
        /// Called from <see cref="CoreHub.AddNotification"/>, which the managers reach without
        /// a request in hand, so the addressee comes from
        /// <see cref="ISessionManager.GetCurrentIdentityId"/> with a null request: the
        /// signed-in user of the request that started this call chain. An act nobody is signed
        /// in for is not announced to anybody — the notification is dropped rather than
        /// delivered to a person who did not cause it, which is what the seeded-admin fallback
        /// used to do.
        /// </remarks>
        /// <param name="titleKey">The translation key of the heading.</param>
        /// <param name="messageKey">The translation key of the message.</param>
        /// <param name="subject">What the notification is about, or <see langword="null"/>.</param>
        /// <param name="targetUri">The path the notification links to, or <see langword="null"/>.</param>
        /// <param name="subjectIcon">
        /// The path the icon of the record is served from, or <see langword="null"/>.
        /// </param>
        /// <returns>The recorded notification, or <see langword="null"/>.</returns>
        public UserNotification Record(string titleKey, string messageKey, string subject = null, string targetUri = null, string subjectIcon = null)
        {
            return Record(titleKey, messageKey, subject, targetUri, subjectIcon, out _);
        }

        /// <summary>
        /// Delivers an event and determines whether the acting session should display a popup.
        /// </summary>
        /// <param name="titleKey">The event title key.</param>
        /// <param name="messageKey">The event message key or literal message.</param>
        /// <param name="subject">The optional subject of the event.</param>
        /// <param name="targetUri">The optional destination in the application.</param>
        /// <param name="subjectIcon">The optional icon of the affected record.</param>
        /// <param name="popup">Receives the popup choice for the acting session.</param>
        /// <param name="mail">Whether the event may reach the recipient by e-mail; false when the
        /// caller writes to them itself.</param>
        /// <param name="actorId">Who caused the event, <see cref="Guid.Empty"/> for nobody known, or null for the recipient.</param>
        /// <returns>The stored notification or null when no entry was created.</returns>
        internal UserNotification Record(string titleKey, string messageKey, string subject, string targetUri,
            string subjectIcon, out bool popup, bool mail = true, Guid? actorId = null)
        {
            popup = false;
            if (string.IsNullOrWhiteSpace(titleKey) || string.IsNullOrWhiteSpace(messageKey))
            {
                return null;
            }

            var ownerId = CoreHub.SessionManager?.GetCurrentIdentityId(null) ?? Guid.Empty;

            if (ownerId == Guid.Empty)
            {
                return null;
            }

            NotificationPreferences preferences;
            try
            {
                preferences = NotificationPreferences.Get(ownerId);
            }
            catch (Exception exception)
            {
                // notification storage unavailable during a business operation
                _httpServerContext?.Log?.Exception(exception);
                return null;
            }

            var topic = NotificationPreferences.Topic(titleKey, messageKey);
            var inApp = preferences["InApp" + topic];
            var email = mail && preferences["Email" + topic];
            popup = inApp && preferences.Popups;
            if (!inApp && !email)
            {
                return null;
            }

            var notification = new UserNotification
            {
                OwnerId = ownerId,
                // who caused the event: the addressee, because a manager announces what the
                // caller just did back to the caller, unless the caller names somebody else
                // (Guid.Empty is nobody and is never stored)
                ActorId = actorId is Guid actor ? (actor == Guid.Empty ? null : actor) : ownerId,
                TitleKey = titleKey,
                MessageKey = messageKey,
                Subject = subject,
                TargetUri = targetUri,
                SubjectIcon = subjectIcon,
                Read = false,
                Created = DateTime.UtcNow
            };

            if (email)
            {
                SendEmail(notification, topic);
            }

            if (!inApp)
            {
                return null;
            }

            try
            {
                ModelHub.Add(notification);
            }
            catch (Exception)
            {
                // recording is best-effort: a notification that cannot be stored must not take
                // down the operation that raised it. The toast still appears.
                return null;
            }

            NotificationRecorded?.Invoke(this, notification);
            _ = AnnounceAsync(ownerId, DataChangeOperation.Created);

            return notification;
        }

        /// <summary>
        /// Hands a plain text event summary for the recipient to the mail plugin.
        /// </summary>
        /// <param name="notification">The addressed notification.</param>
        /// <param name="topic">The topic selected by the recipient.</param>
        private void SendEmail(UserNotification notification, string topic)
        {
            try
            {
                var mail = CoreHub.NotificationMailManager;
                if (!mail.IsAvailable)
                {
                    return;
                }

                var account = CoreHub.IdentityManager.GetIdentity(notification.OwnerId);
                if (account?.State != IdentityState.Active || string.IsNullOrWhiteSpace(account.Email))
                {
                    return;
                }

                var culture = UiLanguage.FromCode(account.Language) is { } language
                    ? CultureInfo.GetCultureInfo(language.Code)
                    : WebEx.CurrentRequest?.Culture ?? _httpServerContext?.Culture ?? CultureInfo.CurrentCulture;
                var label = I18N.Translate(culture, "kleenestar.core:profile.notifications.topic." + topic.ToLowerInvariant());
                var title = I18N.Translate(culture, notification.TitleKey);
                var message = I18N.Translate(culture, notification.MessageKey);

                if (notification.ActorId is Guid actorId && actorId != notification.OwnerId
                    && CoreHub.IdentityManager.GetIdentity(actorId)?.Name is { Length: > 0 } actor)
                {
                    message = $"{actor}: {message}";
                }

                var body = string.IsNullOrWhiteSpace(notification.Subject)
                    ? message
                    : $"{message}\n\n{notification.Subject}";

                mail.Send
                (
                    $"kleenestar-notification-{notification.Id:N}",
                    account.Email.Trim(),
                    // the key in the subject lets a reply by mail find the object again
                    string.IsNullOrWhiteSpace(notification.Subject)
                        ? $"KleeneStar · {label}"
                        : $"KleeneStar · {label} [{notification.Subject}]",
                    $"{title}\n\n{body}"
                );
            }
            catch (Exception exception)
            {
                // independent delivery failure after the original action
                _httpServerContext?.Log?.Exception(exception);
            }
        }

        /// <summary>
        /// Returns the notifications of the identity the request is served for, newest first.
        /// </summary>
        /// <param name="request">The current HTTP request.</param>
        /// <param name="unreadOnly">Whether to return only the ones not yet seen.</param>
        /// <param name="limit">The largest number of rows to return; 0 for all of them.</param>
        /// <returns>An enumerable collection of notifications (possibly empty).</returns>
        public IEnumerable<UserNotification> GetNotifications(IRequest request, bool unreadOnly = false, int limit = 0)
        {
            return ModelHub.GetUserNotifications
            (
                CoreHub.SessionManager.GetCurrentIdentityId(request),
                unreadOnly,
                limit
            );
        }

        /// <summary>
        /// Returns how many notifications the identity the request is served for has not seen.
        /// </summary>
        /// <param name="request">The current HTTP request.</param>
        /// <returns>The number of unread notifications.</returns>
        public int GetUnreadCount(IRequest request)
        {
            return ModelHub.GetUnreadUserNotificationCount(CoreHub.SessionManager.GetCurrentIdentityId(request));
        }

        /// <summary>
        /// Opens a notification of the calling identity and announces the first read to its owner.
        /// </summary>
        /// <param name="request">The request identifying the reader.</param>
        /// <param name="notificationId">The id of the notification.</param>
        /// <returns>The notification or <see langword="null"/> if it is unavailable to the reader.</returns>
        public UserNotification Open(IRequest request, Guid notificationId)
        {
            var ownerId = CoreHub.SessionManager.GetCurrentIdentityId(request);
            var notification = ModelHub.OpenUserNotification(notificationId, ownerId, out var changed);

            if (changed)
            {
                NotificationsChanged?.Invoke(this, ownerId);
                _ = AnnounceAsync(ownerId, DataChangeOperation.Updated);
            }

            return notification;
        }

        /// <summary>
        /// Marks a single notification of the calling identity as seen.
        /// </summary>
        /// <param name="request">The current HTTP request.</param>
        /// <param name="notificationId">The id of the notification.</param>
        /// <returns>The current instance for method chaining.</returns>
        public INotificationCenterManager MarkRead(IRequest request, Guid notificationId)
        {
            Open(request, notificationId);

            return this;
        }

        /// <summary>
        /// Marks every notification of the calling identity as seen.
        /// </summary>
        /// <param name="request">The current HTTP request.</param>
        /// <returns>The current instance for method chaining.</returns>
        public INotificationCenterManager MarkAllRead(IRequest request)
        {
            var ownerId = CoreHub.SessionManager.GetCurrentIdentityId(request);

            if (ModelHub.MarkAllUserNotificationsRead(ownerId) > 0)
            {
                NotificationsChanged?.Invoke(this, ownerId);
                _ = AnnounceAsync(ownerId, DataChangeOperation.Updated);
            }

            return this;
        }

        /// <summary>
        /// Removes a single notification of the calling identity.
        /// </summary>
        /// <param name="request">The current HTTP request.</param>
        /// <param name="notificationId">The id of the notification.</param>
        /// <returns>The current instance for method chaining.</returns>
        public INotificationCenterManager Remove(IRequest request, Guid notificationId)
        {
            var ownerId = CoreHub.SessionManager.GetCurrentIdentityId(request);

            if (ModelHub.RemoveUserNotification(notificationId, ownerId))
            {
                NotificationsChanged?.Invoke(this, ownerId);
                _ = AnnounceAsync(ownerId, DataChangeOperation.Deleted);
            }

            return this;
        }

        /// <summary>
        /// Removes every notification of the calling identity.
        /// </summary>
        /// <param name="request">The current HTTP request.</param>
        /// <returns>The current instance for method chaining.</returns>
        public INotificationCenterManager Clear(IRequest request)
        {
            var ownerId = CoreHub.SessionManager.GetCurrentIdentityId(request);

            if (ModelHub.RemoveUserNotifications(ownerId) > 0)
            {
                NotificationsChanged?.Invoke(this, ownerId);
                _ = AnnounceAsync(ownerId, DataChangeOperation.Deleted);
            }

            return this;
        }

        /// <summary>
        /// Announces a committed change to the owner's bell and notification table.
        /// </summary>
        /// <param name="ownerId">The identity that owns the affected notifications.</param>
        /// <param name="operation">The operation that changed the notification center.</param>
        /// <returns>A task that completes after the queue has attempted delivery.</returns>
        private async Task AnnounceAsync(Guid ownerId, DataChangeOperation operation)
        {
            try
            {
                var queue = _componentHub?.GetComponentManager<MessageQueueManager>();
                var applicationId = CoreHub.ApplicationContext?.ApplicationId;

                if (queue is null || ownerId == Guid.Empty || string.IsNullOrEmpty(applicationId))
                {
                    return;
                }

                var domain = DataChangedNotifier.DomainName(typeof(UserNotification));
                var address = new NotificationAddress(applicationId, ownerId);

                await queue.SendAsync(address, new DataChangedMessage(domain, operation));
            }
            catch (Exception exception)
            {
                // delivery failures after a successful database write
                _httpServerContext?.Log?.Exception(exception);
            }
        }

        /// <summary>
        /// Targets the owner's connections in the application that serves the notification center.
        /// </summary>
        /// <param name="applicationId">The application that serves the bell.</param>
        /// <param name="ownerId">The identity that owns the notifications.</param>
        private sealed class NotificationAddress(string applicationId, Guid ownerId) : IAddress
        {
            /// <summary>
            /// Checks the authenticated socket identity before sending a change signal without content.
            /// </summary>
            /// <param name="session">The client session to check.</param>
            /// <returns>True when the change applies to the connected client.</returns>
            public bool Matches(IClientSession session)
            {
                return Guid.TryParse(session?.IdentityId, out var identityId)
                    && identityId == ownerId
                    && string.Equals(session.ApplicationContext?.ApplicationId, applicationId, StringComparison.OrdinalIgnoreCase);
            }
        }

        /// <summary>
        /// Releases the resources held by the manager.
        /// </summary>
        public void Dispose()
        {
            GC.SuppressFinalize(this);
        }
    }
}
