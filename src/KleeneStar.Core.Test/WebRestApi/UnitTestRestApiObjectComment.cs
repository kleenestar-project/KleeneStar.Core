using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using WebExpress.WebCore.WebMessage;

namespace KleeneStar.Core.Test.WebRestApi
{
    /// <summary>
    /// Tests who changes a comment through the endpoint every thread is written by
    /// (<see cref="RestApiObjectComment"/>).
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestRestApiObjectComment
    {
        /// <summary>
        /// Tests that a comment is changed and removed by its author alone, and only while the
        /// author may comment on the object at all.
        /// </summary>
        [Fact]
        public void OnlyTheAuthorChangesAComment()
        {
            // arrange
            CoreHubFixture.Initialize(nameof(OnlyTheAuthorChangesAComment));
            var authorId = Guid.NewGuid();
            var comment = new Comment { ObjectId = Guid.NewGuid(), AuthorId = authorId, Content = "note" };

            // act & validation
            Assert.True(MayChange(comment, authorId, mayComment: true));
            Assert.False(MayChange(comment, authorId, mayComment: false));
            Assert.False(MayChange(comment, Guid.NewGuid(), mayComment: true));
            Assert.False(MayChange(comment, Guid.Empty, mayComment: true));

            // a comment whose author is unknown belongs to nobody, not to an unknown caller
            Assert.False(MayChange(new Comment { ObjectId = comment.ObjectId, Content = "note" }, Guid.Empty, mayComment: true));
        }

        /// <summary>
        /// Asks the endpoint for an account.
        /// </summary>
        /// <param name="comment">The comment.</param>
        /// <param name="callerId">The account.</param>
        /// <param name="mayComment">Whether the account may comment on the object.</param>
        /// <returns><see langword="true"/> when the comment may be changed.</returns>
        private static bool MayChange(Comment comment, Guid callerId, bool mayComment)
        {
            using (CoreHub.SessionManager.BeginIdentity(callerId))
            {
                return new Endpoint(mayComment).Asks(comment);
            }
        }

        /// <summary>
        /// The endpoint of a thread everybody or nobody comments on.
        /// </summary>
        /// <param name="mayComment">Whether the caller may comment.</param>
        private sealed class Endpoint(bool mayComment) : RestApiObjectComment
        {
            /// <summary>
            /// Asks whether the caller may change a comment.
            /// </summary>
            /// <param name="comment">The comment.</param>
            /// <returns><see langword="true"/> when the caller may.</returns>
            public bool Asks(Comment comment)
            {
                return MayChange(comment, null);
            }

            /// <summary>
            /// Returns the object of the thread.
            /// </summary>
            /// <param name="request">The request.</param>
            /// <returns>No object.</returns>
            protected override Guid ResolveObjectId(IRequest request)
            {
                return Guid.Empty;
            }

            /// <summary>
            /// Determines whether the caller sees internal notes.
            /// </summary>
            /// <param name="objectId">The object.</param>
            /// <param name="request">The request.</param>
            /// <returns><see langword="true"/>.</returns>
            protected override bool SeesInternal(Guid objectId, IRequest request)
            {
                return true;
            }

            /// <summary>
            /// Determines whether the caller writes internal notes.
            /// </summary>
            /// <param name="objectId">The object.</param>
            /// <param name="request">The request.</param>
            /// <returns><see langword="true"/>.</returns>
            protected override bool MayWriteInternal(Guid objectId, IRequest request)
            {
                return true;
            }

            /// <summary>
            /// Determines whether the caller may comment.
            /// </summary>
            /// <param name="objectId">The object.</param>
            /// <param name="request">The request.</param>
            /// <returns>The answer the test chose.</returns>
            protected override bool MayCommentOn(Guid objectId, IRequest request)
            {
                return mayComment;
            }
        }
    }
}
