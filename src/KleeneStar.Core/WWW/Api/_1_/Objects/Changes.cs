using KleeneStar.Core.WebRestApi;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WWW.Api._1_.Objects
{
    /// <summary>
    /// REST endpoint that tells the reader of an open object page who else changed the object
    /// since the page was rendered. The URL is the fixed <c>/api/1/objects/changes</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The data change channel announces a commit with the object's id only. The page brings
    /// itself up to date on that announcement; to say <em>who</em> changed the record, the
    /// change notice script (<see cref="WebInclude.IncludeObjectChangeNoticeScript"/>) asks here
    /// with the revision it knows, which the page was rendered with
    /// (<see cref="WebFragment.Object.ObjectRefreshFragment.RevisionMetaName"/>).
    /// </para>
    /// <para>
    /// <c>GET {base}?id={objectId}&amp;after={revision}</c> answers
    /// <c>{ revision, notifications: [{ id, heading, message, icon, headingIcon, type, durability }] }</c>:
    /// the revision of the head now, and per person who committed after the given revision -
    /// the caller's own commits left out - one notification in the shape of WebExpress's popup
    /// notifications, pinned (durability -1) and keyed by object and person, so a second change
    /// of the same person updates the notice on screen instead of stacking another one. A
    /// commit without an author (the system) is reported as an automatic change.
    /// </para>
    /// <para>
    /// The object is read through <see cref="WebManager.IObjectManager"/> narrowed by
    /// <see cref="WebPermission.ContentVisibility"/>, so the answer is <c>404</c> for an object
    /// the caller may not see, as for one that does not exist; <c>400</c> for a malformed id.
    /// </para>
    /// </remarks>
    [Title("kleenestar.core:object.changed.api.title")]
    [Cache]
    public sealed class Changes : IRestApi
    {
        /// <summary>
        /// The most commits read per question; a page that was open for a long time is told
        /// about the people of the newest ones.
        /// </summary>
        private const int Limit = 200;

        /// <summary>
        /// The alert class the notifications carry (a warning, as the page shows an older state
        /// until it has brought itself up to date).
        /// </summary>
        private const string AlertType = "alert-warning";

        /// <summary>
        /// The icon in front of the heading, a symbol of WebExpress's icon set: the warning
        /// triangle that goes with the alert type.
        /// </summary>
        private const string HeadingIcon = "triangle-exclamation";

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Changes()
        {
        }

        /// <summary>
        /// Handles <c>GET {base}?id={objectId}&amp;after={revision}</c>.
        /// </summary>
        /// <param name="request">The request carrying the object id and the known revision.</param>
        /// <returns>
        /// <c>200</c> with the current revision and the notifications, <c>400</c> for a missing
        /// or malformed id, or <c>404</c> when the object does not exist or is hidden from the
        /// caller.
        /// </returns>
        [Method(RequestMethod.GET)]
        public IResponse Retrieve(IRequest request)
        {
            if (JsonApi.ParseId(request?.GetParameter("id")?.Value) is not Guid id)
            {
                return new ResponseBadRequest();
            }

            // read through the object manager, so the security level is judged as well
            var @object = CoreHub.ObjectManager
                .GetObjects(WebPermission.ContentVisibility.Restrict(new Query<Model.Entities.Object>().WhereEquals(x => x.Id, id)))
                .FirstOrDefault();

            if (@object is null)
            {
                return new ResponseNotFound();
            }

            var after = int.TryParse(request.GetParameter("after")?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var known)
                ? Math.Max(known, 0)
                : CoreHub.CommitManager.GetHeadNumber(@object.Id);

            var caller = CoreHub.SessionManager.GetCurrentIdentityId(request);
            var commits = CoreHub.CommitManager.GetCommitsAfter(@object.Id, after, Limit).ToList();
            var revision = commits.Count > 0 ? commits.Max(x => x.Number) : after;

            var notifications = LatestOfOthers(commits, caller)
                .Select(x => Describe(@object, x, request))
                .ToList();

            return JsonApi.Json(new { revision, notifications });
        }

        /// <summary>
        /// Picks the commits a reader is told about: per author the newest one, the reader's own
        /// left out, ordered by when each author last committed. Commits without an author (the
        /// system) count as one author.
        /// </summary>
        /// <param name="commits">The commits after the revision the reader knows.</param>
        /// <param name="caller">The reader, or <see cref="Guid.Empty"/> for nobody signed in, whose
        /// commits are then all reported.</param>
        /// <returns>The newest commit per other author, oldest author first.</returns>
        public static IReadOnlyList<Model.Entities.Commit> LatestOfOthers(IEnumerable<Model.Entities.Commit> commits, Guid caller)
        {
            return (commits ?? [])
                .Where(x => x is not null)
                .Where(x => caller == Guid.Empty || x.CreatedById != caller)
                .GroupBy(x => x.CreatedById ?? Guid.Empty)
                .Select(x => x.MaxBy(y => y.Number))
                .OrderBy(x => x.Number)
                .ToList();
        }

        /// <summary>
        /// Builds the notice of one person's changes, in the shape the popup notification control
        /// of WebExpress renders.
        /// </summary>
        /// <param name="object">The changed object.</param>
        /// <param name="latest">The newest commit of the person.</param>
        /// <param name="request">The request, used to localize the texts.</param>
        /// <returns>The notification.</returns>
        private static object Describe(Model.Entities.Object @object, Model.Entities.Commit latest, IRequest request)
        {
            var authorId = latest.CreatedById ?? Guid.Empty;
            var name = latest.CreatedBy?.Name ?? latest.CreatedByName;

            var message = authorId == Guid.Empty || string.IsNullOrWhiteSpace(name)
                ? WebUtility.HtmlEncode(I18N.Translate(request, "kleenestar.core:object.changed.message.system"))
                : I18N.Translate(request, "kleenestar.core:object.changed.message", WebUtility.HtmlEncode(name));

            return new
            {
                id = $"kleenestar-object-changed-{@object.Id:N}-{authorId:N}",
                heading = I18N.Translate(request, "kleenestar.core:object.changed.heading", @object.Key),
                message,
                icon = latest.CreatedBy?.Avatar?.Uri?.ToString(),
                headingIcon = HeadingIcon,
                type = AlertType,
                durability = -1
            };
        }
    }
}
