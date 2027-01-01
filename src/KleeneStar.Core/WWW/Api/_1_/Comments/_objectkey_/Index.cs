using KleeneStar.Core.WebAttribute;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebPermission;
using KleeneStar.Core.WebRestApi;
using System;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;

namespace KleeneStar.Core.WWW.Api._1_.Comments._objectkey_
{
    /// <summary>
    /// The comment thread of an object on the operator side.
    /// </summary>
    [Title("kleenestar.core:comment.api.title")]
    [ObjectKeySegment]
    [IncludeSubPaths(true)]
    [Cache]
    [WriteScope(Model.Entities.AccessTokenScope.WriteTickets)]
    public sealed class Index : RestApiObjectComment
    {
        /// <summary>
        /// Resolves the object the request addresses.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The object, or an empty identifier.</returns>
        protected override Guid ResolveObjectId(IRequest request)
        {
            var keyParam = request?.GetParameter<ObjectKeyParameter>();
            if (string.IsNullOrEmpty(keyParam?.Value))
            {
                return Guid.Empty;
            }

            // through the object manager, so an object the caller may not read - by its
            // permissions or its security level - has no thread to show either
            return CoreHub.ObjectManager.GetObjectByKey(keyParam.Value)?.Id ?? Guid.Empty;
        }

        /// <summary>
        /// Tells whether the caller reads the internal notes.
        /// </summary>
        /// <param name="objectId">The object.</param>
        /// <param name="request">The request.</param>
        /// <returns>True when they do.</returns>
        protected override bool SeesInternal(Guid objectId, IRequest request)
        {
            return CommentAudience.SeesInternal(CoreHub.ObjectManager.GetObject(objectId));
        }

        /// <summary>
        /// Tells whether the caller may write an internal note.
        /// </summary>
        /// <param name="objectId">The object.</param>
        /// <param name="request">The request.</param>
        /// <returns>True when they may.</returns>
        protected override bool MayWriteInternal(Guid objectId, IRequest request)
        {
            return CoreHub.ObjectManager.GetObject(objectId) is { } @object && CommentAudience.MayWriteInternal(@object);
        }

        /// <summary>
        /// Tells whether the caller may comment on the object.
        /// </summary>
        /// <param name="objectId">The object.</param>
        /// <param name="request">The request.</param>
        /// <returns>True when they may.</returns>
        protected override bool MayCommentOn(Guid objectId, IRequest request)
        {
            var @object = CoreHub.ObjectManager.GetObject(objectId);

            // the home page takes no comments
            return @object is not null
                && !CoreHub.WorkspaceManager.IsHome(@object)
                && ContentAuthorization.MayWrite(@object, request, typeof(global::KleeneStar.Core.WebPermissions.ObjectCommentPermission));
        }
    }
}
