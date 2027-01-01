using KleeneStar.Core.WebFragment.Notification;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebCore.WebUri;
using WebExpress.WebIndex.Queries;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Api._1_.Notifications
{
    /// <summary>
    /// Serves the notification center table: the in-app notifications addressed to the calling
    /// identity, newest first.
    /// </summary>
    /// <remarks>
    /// The rows are always confined to the caller's own notifications. The <c>scope</c> query
    /// parameter narrows them further to the unread ones, which is how the sidebar switches
    /// between "all" and "unread" without a second endpoint.
    /// </remarks>
    [Title("kleenestar.core:notification.center.title")]
    [Cache]
    public sealed class Table : KleeneStarRestApiTable<UserNotification>
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Table()
        {
        }

        /// <summary>
        /// Creates a new instance of an object that implements the IQueryContext interface.
        /// </summary>
        /// <returns>An IQueryContext instance.</returns>
        protected override IQueryContext CreateContext()
        {
            return ModelHub.CreateDbContext();
        }

        /// <summary>
        /// Retrieves the collection of columns.
        /// </summary>
        /// <param name="request">The triggering request.</param>
        /// <returns>The default columns.</returns>
        protected override IEnumerable<RestApiTableColumn> RetrieveDefaultColumns(IRequest request)
        {
            yield return new RestApiTableColumn()
            {
                Id = "event",
                Label = I18N.Translate(request, "kleenestar.core:notification.center.column.event"),
                Width = 260,
                Visible = true,
                Template = new RestApiTableColumnTemplateChip("danger", solid: true)
            };

            yield return new RestApiTableColumn()
            {
                Id = "message",
                Label = I18N.Translate(request, "kleenestar.core:notification.center.column.message"),
                Visible = true
            };

            yield return new RestApiTableColumn()
            {
                Id = "subject",
                Label = I18N.Translate(request, "kleenestar.core:notification.center.column.subject"),
                Visible = true
            };

            yield return new RestApiTableColumn()
            {
                Id = "actor",
                Label = I18N.Translate(request, "kleenestar.core:notification.center.column.actor"),
                Visible = true,
                Template = new RestApiTableColumnTemplateAvatar()
            };

            yield return new RestApiTableColumn()
            {
                Id = "state",
                Label = I18N.Translate(request, "kleenestar.core:notification.center.column.state"),
                Visible = false,
                Template = new RestApiTableColumnTemplateChip("secondary")
                {
                    Items =
                    [
                        new() { Id = "read", Text = I18N.Translate(request, "kleenestar.core:notification.center.state.read"), Color = "secondary" },
                        new() { Id = "unread", Text = I18N.Translate(request, "kleenestar.core:notification.center.state.unread"), Color = "danger" }
                    ]
                }
            };

            yield return new RestApiTableColumn()
            {
                Id = "created",
                Label = I18N.Translate(request, "kleenestar.core:notification.center.column.created"),
                Visible = true,
                Template = TableTemplates.Moments(request)
            };
        }

        /// <summary>
        /// Counts the reader's matching notifications before the framework applies paging.
        /// </summary>
        /// <param name="query">The filters and ordering selected by the reader.</param>
        /// <param name="context">The database context shared with the page query.</param>
        /// <param name="request">The request identifying the reader and the sidebar scope.</param>
        /// <returns>The total number of matching notifications.</returns>
        protected override int RetrieveTotal(IQuery<UserNotification> query, IQueryContext context, IRequest request)
        {
            return SelectNotifications(query, context, request).Count();
        }

        /// <summary>
        /// Applies the table query to the notifications visible in the selected sidebar scope.
        /// </summary>
        /// <param name="query">The table query with optional paging.</param>
        /// <param name="context">The database context for the table.</param>
        /// <param name="request">The request identifying the reader and the sidebar scope.</param>
        /// <returns>The matching notifications of the current reader.</returns>
        private static IQueryable<UserNotification> SelectNotifications(IQuery<UserNotification> query, IQueryContext context, IRequest request)
        {
            var ownerId = CoreHub.SessionManager.GetCurrentIdentityId(request);
            var notifications = ModelHub.QueryUserNotifications((KleeneStarDbContext)context, ownerId, IsUnreadScope(request));

            return query.Apply(notifications);
        }

        /// <summary>
        /// Retrieves the table rows matching the query.
        /// </summary>
        /// <param name="query">The query criteria carrying search, filters and paging.</param>
        /// <param name="context">The context in which the query is executed.</param>
        /// <param name="columns">The columns the rows are built for.</param>
        /// <param name="request">The triggering request.</param>
        /// <returns>The matching rows.</returns>
        protected override IEnumerable<RestApiTableRow> RetrieveRows
        (
            IQuery<UserNotification> query,
            IQueryContext context,
            IEnumerable<RestApiTableColumn> columns,
            IRequest request
        )
        {
            return SelectNotifications(query, context, request)
                .ToList()
                .Select(x => new RestApiTableRow
                {
                    Id = x.Id.ToString(),
                    Cells = BuildCells(x, columns, request),
                    Image = x.SubjectIcon ?? ResolveActorImage(x),
                    Icon = ResolveEventIcon(x),
                    Options = GetOptions(x, request).Select(o => o.ToJson()),
                    PrimaryAction = NotificationDetailModalFragment.Open(x.Id, request).ToJson()
                });
        }

        /// <summary>
        /// Builds one cell for each column in the reader's saved order.
        /// </summary>
        /// <param name="notification">The notification displayed in the row.</param>
        /// <param name="columns">The columns in the order sent to the table.</param>
        /// <param name="request">The request that determines the language and date format.</param>
        /// <returns>The cells in the same order as the supplied columns.</returns>
        private static IEnumerable<RestApiTableCell> BuildCells
        (
            UserNotification notification,
            IEnumerable<RestApiTableColumn> columns,
            IRequest request
        )
        {
            foreach (var column in columns)
            {
                if (column.Id == "event")
                {
                    yield return EventCell(notification, request);
                    continue;
                }

                yield return new RestApiTableCell
                {
                    Content = (object)(column.Id) switch
                    {
                        "message" => I18N.Translate(request, notification.MessageKey),
                        "subject" => notification.Subject,
                        "actor" => TableTemplates.Person
                        (
                            notification.ActorId is Guid actorId ? CoreHub.IdentityManager.GetIdentity(actorId) : null,
                            DescribeActor(notification, request)
                        ),
                        "state" => notification.Read ? "read" : "unread",
                        "created" => TableTemplates.Moment(notification.Created),
                        _ => string.Empty
                    }
                };
            }
        }

        /// <summary>
        /// Appends a localized badge to the event name while the notification is unread.
        /// </summary>
        /// <param name="notification">The notification displayed in the row.</param>
        /// <param name="request">The request that determines the display language.</param>
        /// <returns>The event cell with the current read state.</returns>
        private static RestApiTableCell EventCell(UserNotification notification, IRequest request)
        {
            return new RestApiTableCell
            {
                Content = new RestApiTableCellChips
                {
                    Text = I18N.Translate(request, notification.TitleKey),
                    Chips = notification.Read ? [] : [I18N.Translate(request, "kleenestar.core:notification.center.state.unread")]
                }
            };
        }

        /// <summary>
        /// Applies the free-text search to the query. A notification is found by what it says
        /// and by what it is about, which is what a reader remembers of it.
        /// </summary>
        /// <param name="filter">The search term, or null when nothing was typed.</param>
        /// <param name="query">The query to narrow.</param>
        /// <param name="request">The triggering request.</param>
        /// <returns>The narrowed query.</returns>
        protected override IQuery<UserNotification> Filter(string filter, IQuery<UserNotification> query, IRequest request)
        {
            if (string.IsNullOrWhiteSpace(filter) || filter == "null")
            {
                return query;
            }

            return query.WhereContainsIgnoreCase(x => x.Subject, filter);
        }

        /// <summary>
        /// Applies the quick filters to the query. They select by what happened, which is the
        /// distinction a full center is usually scanned along.
        /// </summary>
        /// <param name="filters">The active quick filter ids.</param>
        /// <param name="query">The query to narrow.</param>
        /// <param name="request">The triggering request.</param>
        /// <returns>The narrowed query.</returns>
        protected override IQuery<UserNotification> Filter(IEnumerable<string> filters, IQuery<UserNotification> query, IRequest request)
        {
            foreach (var filter in filters.Where(f => f.StartsWith("qf_", StringComparison.OrdinalIgnoreCase)))
            {
                switch (filter[3..].ToLowerInvariant())
                {
                    case "unread":
                        query = query.Where(x => !x.Read);
                        break;
                    case "read":
                        query = query.Where(x => x.Read);
                        break;
                    case "created":
                        query = query.Where(x => x.TitleKey.EndsWith(".created"));
                        break;
                    case "updated":
                        query = query.Where(x => x.TitleKey.EndsWith(".updated"));
                        break;
                    case "deleted":
                        query = query.Where(x => x.TitleKey.EndsWith(".deleted"));
                        break;
                    default:
                        continue;
                }
            }

            return query;
        }

        /// <summary>
        /// Returns the name of the identity that caused the event.
        /// </summary>
        /// <remarks>
        /// An event without a person behind it — a scheduled job, an SLA that ran out — is
        /// named as the system rather than left blank, so the column reads as an answer instead
        /// of a gap.
        /// </remarks>
        /// <param name="notification">The notification the row shows.</param>
        /// <param name="request">The triggering request.</param>
        /// <returns>The name of the actor.</returns>
        internal static string DescribeActor(UserNotification notification, IRequest request)
        {
            if (!notification.ActorId.HasValue)
            {
                return I18N.Translate(request, "kleenestar.core:notification.center.actor.system");
            }

            return CoreHub.IdentityManager.GetIdentity(notification.ActorId.Value)?.Name
                ?? I18N.Translate(request, "kleenestar.core:notification.center.actor.system");
        }

        /// <summary>
        /// Returns the picture of the identity that caused the event, used when the record the
        /// notification is about carries no icon of its own.
        /// </summary>
        /// <param name="notification">The notification the row shows.</param>
        /// <returns>The path of the picture, or <see langword="null"/>.</returns>
        private static string ResolveActorImage(UserNotification notification)
        {
            if (!notification.ActorId.HasValue)
            {
                return null;
            }

            return CoreHub.IdentityManager.GetIdentity(notification.ActorId.Value)?.Avatar?.Uri?.ToString();
        }

        /// <summary>
        /// Returns the glyph describing what happened, shown when neither the record nor the
        /// actor offers a picture.
        /// </summary>
        /// <param name="notification">The notification the row shows.</param>
        /// <returns>The CSS class of the icon.</returns>
        private static string ResolveEventIcon(UserNotification notification)
        {
            var key = notification.TitleKey ?? string.Empty;

            if (key.EndsWith(".created", StringComparison.OrdinalIgnoreCase))
            {
                return new IconPlus().Class;
            }

            if (key.EndsWith(".updated", StringComparison.OrdinalIgnoreCase))
            {
                return new IconPen().Class;
            }

            if (key.EndsWith(".deleted", StringComparison.OrdinalIgnoreCase))
            {
                return new IconTrashCan().Class;
            }

            return new IconBell().Class;
        }

        /// <summary>
        /// Returns whether the request asks for the unread notifications only.
        /// </summary>
        /// <param name="request">The triggering request.</param>
        /// <returns><c>true</c> when the caller asked for the unread scope.</returns>
        private static bool IsUnreadScope(IRequest request)
        {
            return string.Equals(request?.GetParameter("scope")?.Value, "unread", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Retrieves the row options: mark a single notification as seen, or remove it.
        /// </summary>
        /// <param name="row">The notification the options act on.</param>
        /// <param name="request">The triggering request.</param>
        /// <returns>The options of the row.</returns>
        private static IEnumerable<RestApiOption> GetOptions(UserNotification row, IRequest request)
        {
            if (!row.Read)
            {
                yield return new RestApiOptionCustom(request)
                {
                    Text = I18N.Translate(request, "kleenestar.core:notification.center.markread"),
                    Icon = new IconCheck(),
                    Uri = BuildUri<global::KleeneStar.Core.WWW.Notifications.Read>(row, request)
                };
            }

            yield return new RestApiOptionDelete(request)
            {
                Icon = new IconTrashCan(),
                Uri = BuildUri<global::KleeneStar.Core.WWW.Notifications.Delete>(row, request)
            };
        }

        /// <summary>
        /// Builds the route of an action page addressing the given notification.
        /// </summary>
        /// <typeparam name="TEndpoint">The action page to address.</typeparam>
        /// <param name="row">The notification the action acts on.</param>
        /// <param name="request">The triggering request, used to bind the route.</param>
        /// <returns>The bound route, or <see langword="null"/>.</returns>
        private static IUri BuildUri<TEndpoint>(UserNotification row, IRequest request)
            where TEndpoint : WebExpress.WebCore.WebEndpoint.IEndpoint
        {
            return CoreHub.GetUri<TEndpoint>()?
                .BindParameters(request)
                .Add(new UriQuery("id", row.Id.ToString()));
        }
    }
}
