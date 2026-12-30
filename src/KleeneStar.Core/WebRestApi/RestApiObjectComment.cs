using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebAttribute;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebPermission;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// The comment thread of one object, as the comment control of the framework reads and
    /// writes it. Which object the address names, and who may read and write in its thread, is
    /// answered by the derived endpoint: the operator side judges by grants, the customer
    /// portal by the access rule of a request.
    /// </summary>
    public abstract class RestApiObjectComment : RestApiComment<Comment>
    {
        /// <summary>
        /// Resolves the object the request addresses.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The object, or an empty identifier when the caller may not read it.</returns>
        protected abstract Guid ResolveObjectId(IRequest request);

        /// <summary>
        /// Tells whether the caller reads the internal notes of the service team.
        /// </summary>
        /// <param name="objectId">The object.</param>
        /// <param name="request">The request.</param>
        /// <returns>True when they do.</returns>
        protected abstract bool SeesInternal(Guid objectId, IRequest request);

        /// <summary>
        /// Tells whether the caller may write an internal note.
        /// </summary>
        /// <param name="objectId">The object.</param>
        /// <param name="request">The request.</param>
        /// <returns>True when they may.</returns>
        protected abstract bool MayWriteInternal(Guid objectId, IRequest request);

        /// <summary>
        /// Tells whether the caller may comment on the object.
        /// </summary>
        /// <param name="objectId">The object.</param>
        /// <param name="request">The request.</param>
        /// <returns>True when they may.</returns>
        protected abstract bool MayCommentOn(Guid objectId, IRequest request);

        /// <summary>
        /// Tells whether the caller may edit or delete a comment they may read: its author alone,
        /// as long as they may comment on the object.
        /// </summary>
        /// <param name="comment">The comment.</param>
        /// <param name="request">The request.</param>
        /// <returns>True when they may.</returns>
        protected virtual bool MayChange(Comment comment, IRequest request)
        {
            var callerId = ResolveAuthorId(request);

            return callerId != Guid.Empty && callerId == comment.AuthorId && MayCommentOn(comment.ObjectId, request);
        }

        /// <summary>
        /// Tells whether the caller may pin a comment.
        /// </summary>
        /// <param name="comment">The comment.</param>
        /// <param name="request">The request.</param>
        /// <returns>True when they may.</returns>
        protected virtual bool MayPin(Comment comment, IRequest request)
        {
            return MayCommentOn(comment.ObjectId, request);
        }

        /// <summary>
        /// Stores a new comment or reply.
        /// </summary>
        /// <param name="comment">The comment.</param>
        /// <param name="request">The request.</param>
        /// <returns>The identifier it was stored under.</returns>
        protected virtual Guid Store(Comment comment, IRequest request)
        {
            CoreHub.CommentManager.Add(comment);

            return comment.Id;
        }

        /// <summary>
        /// Returns the comments attached to the object addressed by the URL
        /// <c>{objectkey}</c> segment. Top-level comments are returned in chronological
        /// order; their replies are nested in <see cref="RestApiCommentItem.Replies"/>.
        /// Soft-deleted comments are returned with a redacted body so that the UI can
        /// still render the placeholder ("[deleted]") while the thread structure stays
        /// intact.
        /// </summary>
        /// <param name="query">The query criteria supplied by the control.</param>
        /// <param name="context">The query context.</param>
        /// <param name="request">The HTTP request providing operational context.</param>
        /// <returns>The materialized list of comment items.</returns>
        protected override IEnumerable<RestApiCommentItem> RetrieveComments(IQuery<Comment> query, IQueryContext context, IRequest request)
        {
            var objectId = ResolveObjectId(request);
            if (objectId == Guid.Empty)
            {
                return [];
            }

            // the service team's notes stay with the service team: a customer reading the same
            // object is shown the public part of the conversation only
            var seesInternal = SeesInternal(objectId, request);

            using var db = ModelHub.CreateDbContext();
            var all = db.Comments
                .Include(c => c.Author)
                .Include(c => c.Likes).ThenInclude(l => l.Author)
                .Include(c => c.Reactions).ThenInclude(r => r.Author)
                .AsNoTracking()
                .Where(c => c.ObjectId == objectId)
                .ToList()
                .Where(c => CommentAudience.Reaches(c, seesInternal))
                .ToList();

            var byParent = all.Where(c => c.ParentCommentId.HasValue)
                              .GroupBy(c => c.ParentCommentId.Value)
                              .ToDictionary(g => g.Key, g => g.OrderBy(c => c.Created).ToList());

            return all
                .Where(c => !c.ParentCommentId.HasValue)
                .OrderByDescending(c => c.IsPinned)
                .ThenBy(c => c.Created)
                .Select(c => ToItem(c, byParent, request))
                .ToList();
        }

        /// <summary>
        /// Creates a new top-level comment on the addressed object. The author is the
        /// session's authenticated identity, or <see cref="FallbackAuthorId"/> when no
        /// authenticated identity is present.
        /// </summary>
        /// <param name="payload">The submitted body / category / labels.</param>
        /// <param name="context">The query context.</param>
        /// <param name="request">The HTTP request providing operational context.</param>
        /// <returns>The created comment, mapped to the REST DTO.</returns>
        protected override RestApiCommentItem CreateComment(RestApiCommentPayload payload, IQueryContext context, IRequest request)
        {
            ArgumentNullException.ThrowIfNull(payload);

            var objectId = ResolveObjectId(request);
            var authorId = ResolveAuthorId(request);

            // a comment is somebody's word, so it is not written when nobody can be named for
            // it - the alternative is to sign it with an account that did not write it
            if (objectId == Guid.Empty || authorId == Guid.Empty || ProseText.IsEmpty(payload.Body)
                || !MayCommentOn(objectId, request))
            {
                return null;
            }

            var visibility = ResolveVisibility(payload);

            if (visibility == CommentVisibility.InternalTeam && !MayWriteInternal(objectId, request))
            {
                return null;
            }

            var comment = new Comment
            {
                Id = Guid.NewGuid(),
                ObjectId = objectId,
                AuthorId = authorId,
                Content = payload.Body.Trim(),
                State = CommentState.Active,
                Visibility = visibility,
                Created = DateTime.UtcNow,
                Updated = DateTime.UtcNow
            };

            return ToItem(LoadWithAuthor(Store(comment, request)), parentReplies: null, request);
        }

        /// <summary>
        /// Updates the body of the comment identified by <paramref name="commentId"/>.
        /// The state is automatically bumped to <see cref="CommentState.Edited"/> by
        /// the <see cref="CommentManager.Update"/> path.
        /// </summary>
        /// <param name="commentId">The id of the comment to update.</param>
        /// <param name="payload">The new body content.</param>
        /// <param name="context">The query context.</param>
        /// <param name="request">The HTTP request providing operational context.</param>
        /// <returns>The updated comment mapped to the REST DTO, or <c>null</c> when the
        /// comment does not exist or the body is empty.</returns>
        protected override RestApiCommentItem UpdateComment(string commentId, RestApiCommentPayload payload, IQueryContext context, IRequest request)
        {
            if (!Guid.TryParse(commentId, out var id) || payload is null || ProseText.IsEmpty(payload.Body))
            {
                return null;
            }

            var existing = CoreHub.CommentManager.GetComment(id);
            if (!Reaches(existing, request) || !MayChange(existing, request))
            {
                return null;
            }

            existing.Content = payload.Body.Trim();
            existing.State = CommentState.Edited;
            existing.Updated = DateTime.UtcNow;

            CoreHub.CommentManager.Update(existing);

            return ToItem(LoadWithAuthor(id), parentReplies: null, request);
        }

        /// <summary>
        /// Soft-deletes the comment identified by <paramref name="commentId"/> via
        /// <see cref="CommentManager.SoftDelete"/>. Returns <c>false</c> when the
        /// supplied id is malformed or unknown.
        /// </summary>
        /// <param name="commentId">The id of the comment to delete.</param>
        /// <param name="context">The query context.</param>
        /// <param name="request">The HTTP request providing operational context.</param>
        /// <returns><c>true</c> on success; <c>false</c> otherwise.</returns>
        protected override bool DeleteComment(string commentId, IQueryContext context, IRequest request)
        {
            if (!Guid.TryParse(commentId, out var id))
            {
                return false;
            }

            var existing = CoreHub.CommentManager.GetComment(id);
            if (!Reaches(existing, request) || !MayChange(existing, request))
            {
                return false;
            }

            CoreHub.CommentManager.SoftDelete(id);
            return true;
        }

        /// <summary>
        /// Appends a reply to the parent comment identified by <paramref name="commentId"/>.
        /// </summary>
        /// <param name="commentId">The id of the parent comment.</param>
        /// <param name="reply">The reply body.</param>
        /// <param name="context">The query context.</param>
        /// <param name="request">The HTTP request providing operational context.</param>
        /// <returns>The created reply mapped to the REST DTO, or <c>null</c> when the
        /// parent does not exist or the reply body is empty.</returns>
        protected override RestApiCommentReply AppendReply(string commentId, string reply, IQueryContext context, IRequest request)
        {
            if (!Guid.TryParse(commentId, out var parentId) || string.IsNullOrWhiteSpace(reply))
            {
                return null;
            }

            var authorId = ResolveAuthorId(request);
            var parent = CoreHub.CommentManager.GetComment(parentId);

            if (!Reaches(parent, request) || authorId == Guid.Empty || !MayCommentOn(parent.ObjectId, request))
            {
                return null;
            }

            var replyComment = new Comment
            {
                Id = Guid.NewGuid(),
                ObjectId = parent.ObjectId,
                AuthorId = authorId,
                Content = reply.Trim(),
                State = CommentState.Active,

                // a reply never widens the audience of the thread it hangs under, otherwise
                // answering a service-team note would publish its subject to the requester
                Visibility = parent.Visibility,
                ParentCommentId = parentId,
                Created = DateTime.UtcNow,
                Updated = DateTime.UtcNow
            };

            var loaded = LoadWithAuthor(Store(replyComment, request));
            return new RestApiCommentReply
            {
                Id = loaded.Id.ToString(),
                Author = loaded.Author?.Name ?? "",
                Body = BodyOf(loaded),
                When = FormatTimestamp(loaded.Created)
            };
        }

        /// <summary>
        /// Toggles a like on the comment for the signed-in user. Returns the list of identity
        /// names that currently like the comment.
        /// </summary>
        /// <remarks>
        /// The <paramref name="user"/> the control sends along is ignored: it is a name that
        /// travelled through the browser, and taking it would let a caller like as anybody
        /// whose name they know. Whose like it is, is a question about the session.
        /// </remarks>
        /// <param name="commentId">The id of the comment.</param>
        /// <param name="user">The display name the control sends back; not trusted.</param>
        /// <param name="context">The query context.</param>
        /// <param name="request">The HTTP request providing operational context.</param>
        /// <returns>The current likers.</returns>
        protected override IEnumerable<string> ToggleLike(string commentId, string user, IQueryContext context, IRequest request)
        {
            var authorId = ResolveAuthorId(request);

            if (!Guid.TryParse(commentId, out var id) || authorId == Guid.Empty || !MayCommentOnComment(id, request))
            {
                return [];
            }

            return CoreHub.CommentManager.ToggleLike(id, authorId);
        }

        /// <summary>
        /// Toggles the <see cref="Comment.IsPinned"/> flag for the comment with the
        /// supplied id. Returns the new pin state, or <c>null</c> when no comment
        /// matches.
        /// </summary>
        /// <param name="commentId">The id of the comment.</param>
        /// <param name="context">The query context.</param>
        /// <param name="request">The HTTP request providing operational context.</param>
        /// <returns>The new pin state, or <c>null</c> when no comment matches.</returns>
        protected override bool? TogglePin(string commentId, IQueryContext context, IRequest request)
        {
            // a pin carries no author of its own, but it is still somebody's act: the identity
            // is resolved here so the notification and the audit event the manager raises are
            // attributed to whoever pinned, and so an anonymous caller cannot pin at all
            if (!Guid.TryParse(commentId, out var id) || ResolveAuthorId(request) == Guid.Empty
                || CoreHub.CommentManager.GetComment(id) is not { } pinned || !Reaches(pinned, request) || !MayPin(pinned, request))
            {
                return null;
            }

            return CoreHub.CommentManager.TogglePin(id);
        }

        /// <summary>
        /// Toggles an emoji reaction on the comment for the signed-in user.
        /// </summary>
        /// <remarks>
        /// As with the like, the <paramref name="user"/> the control sends along is ignored in
        /// favour of the session - a reaction says who felt that way about the comment, and a
        /// name from the browser cannot answer that.
        /// </remarks>
        /// <param name="commentId">The id of the comment.</param>
        /// <param name="user">The display name the control sends back; not trusted.</param>
        /// <param name="reaction">The emoji to toggle.</param>
        /// <param name="context">The query context.</param>
        /// <param name="request">The HTTP request providing operational context.</param>
        /// <returns>The reaction map (emoji → identity names) after the toggle.</returns>
        protected override IDictionary<string, IEnumerable<string>> ToggleReaction(string commentId, string user, string reaction, IQueryContext context, IRequest request)
        {
            var authorId = ResolveAuthorId(request);

            if (!Guid.TryParse(commentId, out var id) || authorId == Guid.Empty || !MayCommentOnComment(id, request))
            {
                return new Dictionary<string, IEnumerable<string>>();
            }

            return CoreHub.CommentManager.ToggleReaction(id, authorId, reaction);
        }

        /// <summary>
        /// Returns the audiences the composer offers as its categories: the public one to
        /// everybody who may comment, the service team's to the service team alone.
        /// </summary>
        /// <remarks>
        /// The composer posts the chosen category id as <see cref="RestApiCommentPayload.Category"/>,
        /// which is where the endpoint reads the audience from, so the ids are the visibility
        /// tokens. The framework's six topical categories are not offered: they were stored
        /// nowhere and only hid the one choice the comment does carry.
        /// </remarks>
        /// <param name="context">The query context.</param>
        /// <param name="request">The HTTP request.</param>
        /// <returns>The audiences the caller may address.</returns>
        protected override IEnumerable<RestApiCommentCategory> RetrieveCategories(IQueryContext context, IRequest request)
        {
            var categories = new List<RestApiCommentCategory>
            {
                new()
                {
                    Id = CommentVisibilityExtensions.PublicToken,
                    I18n = CommentVisibility.Public.Text(),
                    Color = "var(--wx-webapp-cat-general, #6b7280)",
                    Background = "var(--wx-webapp-cat-general-bg, #f3f4f6)"
                }
            };

            if (MayWriteInternal(ResolveObjectId(request), request))
            {
                categories.Add(new()
                {
                    Id = CommentVisibilityExtensions.InternalTeamToken,
                    I18n = CommentVisibility.InternalTeam.Text(),
                    Color = "var(--wx-webapp-cat-question, #b45309)",
                    Background = "var(--wx-webapp-cat-question-bg, #fef3c7)"
                });
            }

            return categories;
        }

        /// <summary>
        /// Tells whether the caller reads a comment.
        /// </summary>
        /// <param name="comment">The comment.</param>
        /// <param name="request">The request.</param>
        /// <returns>True when they do.</returns>
        private bool Reaches(Comment comment, IRequest request)
        {
            return comment is not null
                && CommentAudience.Reaches(comment, comment.Visibility != CommentVisibility.InternalTeam || SeesInternal(comment.ObjectId, request));
        }

        /// <summary>
        /// Determines whether the caller may take part in the discussion a comment belongs to.
        /// </summary>
        /// <param name="commentId">The comment.</param>
        /// <param name="request">The HTTP request.</param>
        /// <returns><see langword="true"/> when the caller may comment on its object.</returns>
        private bool MayCommentOnComment(Guid commentId, IRequest request)
        {
            return CoreHub.CommentManager.GetComment(commentId) is { } comment
                && Reaches(comment, request)
                && MayCommentOn(comment.ObjectId, request);
        }

        /// <summary>
        /// Resolves the identity the request is served for - the author of whatever it
        /// writes.
        /// </summary>
        /// <remarks>
        /// It is the signed-in user of the request's session and nothing else. There is
        /// deliberately no fallback: a comment nobody can be named for is refused rather than
        /// signed with the seeded administrator, which is what this endpoint used to do and
        /// what put that person's name under every anonymous word.
        /// </remarks>
        /// <param name="request">The HTTP request.</param>
        /// <returns>The author identity id, or <see cref="Guid.Empty"/> when the caller is not
        /// signed in.</returns>
        private static Guid ResolveAuthorId(IRequest request)
        {
            return CoreHub.SessionManager?.GetCurrentIdentityId(request) ?? Guid.Empty;
        }

        /// <summary>
        /// Returns the display name of the signed-in user, which the comment control marks
        /// its own entries, likes and reactions by.
        /// </summary>
        /// <remarks>
        /// The control sends this string back through the like and reaction routes, and the
        /// endpoint does <b>not</b> take it as the actor - it reads the session again. A name
        /// travelling through the browser is a claim, and honouring it would let anybody like
        /// as somebody else by returning a different one.
        /// </remarks>
        /// <param name="context">The query context.</param>
        /// <param name="request">The HTTP request.</param>
        /// <returns>The current user's display name, or an empty string when nobody is signed
        /// in.</returns>
        protected override string ResolveCurrentUser(IQueryContext context, IRequest request)
        {
            var identityId = ResolveAuthorId(request);

            return identityId == Guid.Empty
                ? string.Empty
                : CoreHub.IdentityManager?.GetIdentity(identityId)?.Name ?? string.Empty;
        }

        /// <summary>
        /// Loads the comment by id together with its author, likes, and reactions for
        /// response mapping.
        /// </summary>
        /// <param name="id">The comment id.</param>
        /// <returns>The comment with its author, likes, and reactions hydrated.</returns>
        private static Comment LoadWithAuthor(Guid id)
        {
            using var db = ModelHub.CreateDbContext();
            return db.Comments
                .Include(c => c.Author)
                .Include(c => c.Likes).ThenInclude(l => l.Author)
                .Include(c => c.Reactions).ThenInclude(r => r.Author)
                .AsNoTracking()
                .FirstOrDefault(c => c.Id == id);
        }

        /// <summary>
        /// Returns the body of a comment as the thread shows it.
        /// </summary>
        /// <param name="comment">The comment.</param>
        /// <returns>The stored editor document or text; blank for a deleted comment.</returns>
        protected virtual string BodyOf(Comment comment)
        {
            return comment.State == CommentState.Deleted ? "" : comment.Content;
        }

        /// <summary>
        /// Maps a <see cref="Comment"/> to its <see cref="RestApiCommentItem"/>
        /// representation, attaching the nested reply collection when one is supplied.
        /// </summary>
        /// <param name="comment">The comment entity.</param>
        /// <param name="parentReplies">A dictionary of parent-id → replies, used when
        /// rendering a top-level comment with its nested replies. Pass <c>null</c> when
        /// mapping a freshly created comment that has no replies yet.</param>
        /// <param name="request">The HTTP request, used to localize the audience label.</param>
        /// <returns>The REST DTO.</returns>
        private RestApiCommentItem ToItem(Comment comment, IReadOnlyDictionary<Guid, List<Comment>> parentReplies, IRequest request)
        {
            if (comment is null)
            {
                return null;
            }

            var item = new RestApiCommentItem
            {
                Id = comment.Id.ToString(),
                Author = comment.Author?.Name ?? "",
                Body = BodyOf(comment),
                When = FormatTimestamp(comment.Created),
                Category = comment.State.ToString(),

                // the operator thread shows every comment, so the narrowed audience has to
                // be legible on the entry itself — otherwise a service-team note is
                // indistinguishable from one the requester can read. Public is the norm and
                // stays unlabelled.
                Labels = comment.Visibility == CommentVisibility.InternalTeam
                    ? [I18N.Translate(request, CommentVisibility.InternalTeam.Text())]
                    : null,
                Pinned = comment.IsPinned,
                Likes = comment.Likes?
                    .OrderBy(l => l.Created)
                    .Select(l => l.Author?.Name ?? "")
                    .Where(n => !string.IsNullOrEmpty(n))
                    .ToList() ?? [],
                Reactions = comment.Reactions is { Count: > 0 }
                    ? comment.Reactions
                        .OrderBy(r => r.Created)
                        .GroupBy(r => r.Emoji)
                        .ToDictionary(
                            g => g.Key,
                            g => (IEnumerable<string>)g.Select(r => r.Author?.Name ?? "")
                                                       .Where(n => !string.IsNullOrEmpty(n))
                                                       .ToList())
                    : new Dictionary<string, IEnumerable<string>>(),
                Edited = comment.State == CommentState.Edited
                    ? new RestApiCommentEditInfo
                    {
                        By = comment.Author?.Name ?? "",
                        When = FormatTimestamp(comment.Updated)
                    }
                    : null
            };

            if (parentReplies is not null && parentReplies.TryGetValue(comment.Id, out var replies))
            {
                item.Replies = replies.Select(r => new RestApiCommentReply
                {
                    Id = r.Id.ToString(),
                    Author = r.Author?.Name ?? "",
                    Body = BodyOf(r),
                    When = FormatTimestamp(r.Created)
                }).ToList();
            }

            return item;
        }

        /// <summary>
        /// Resolves the audience of a newly composed comment from the payload. The
        /// composer has no dedicated visibility field, so the audience travels in
        /// <see cref="RestApiCommentPayload.Category"/> (the free-form slot the control
        /// already round-trips); anything the model does not recognise reads as
        /// <see cref="CommentVisibility.Public"/>, so an operator never narrows the
        /// audience by typo.
        /// </summary>
        /// <param name="payload">The submitted payload.</param>
        /// <returns>The resolved visibility.</returns>
        private static CommentVisibility ResolveVisibility(RestApiCommentPayload payload)
        {
            return CommentVisibilityExtensions.Parse(payload?.Category);
        }

        /// <summary>
        /// Formats a timestamp as an ISO-8601 round-trip string (the format the
        /// client-side control parses).
        /// </summary>
        /// <param name="dt">The timestamp.</param>
        /// <returns>The ISO-8601 string.</returns>
        private static string FormatTimestamp(DateTime dt)
        {
            return dt.ToString("o", CultureInfo.InvariantCulture);
        }
    }
}
