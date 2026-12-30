using KleeneStar.Core.WebRestApi;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;

namespace KleeneStar.Core.WWW.Api._1_.Editor
{
    /// <summary>
    /// Endpoint of the add-on <c>ks-include</c>: the content of a document or a blog post that is
    /// shown within another page (<see cref="EditorInclude"/>).
    /// </summary>
    /// <remarks>
    /// <c>GET ?key=KB-12&amp;page=&amp;around=id,id</c>. A page the reader may not open is answered
    /// like one that does not exist, without a title.
    /// </remarks>
    [Title("kleenestar.core:editor.include.api.title")]
    [Cache]
    public sealed class Include : IRestApi
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Include()
        {
        }

        /// <summary>
        /// Answers the content of the page, or why it is not shown.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns><c>{ state, id, key, summary, uri, document }</c>.</returns>
        [Method(RequestMethod.GET)]
        public IResponse Get(IRequest request)
        {
            var result = EditorInclude.Find
            (
                EditorAddonApi.Parameter(request, "key"),
                EditorAddonApi.Parameter(request, "page"),
                EditorInclude.ParseAround(EditorAddonApi.Parameter(request, "around"))
            );

            return EditorAddonApi.Json(new
            {
                state = result.State.ToString().ToLowerInvariant(),
                id = result.Target?.Id,
                key = result.Target?.Key,
                summary = result.Target?.Summary,
                uri = result.Target is null ? null : CoreHub.ObjectKindManager.ResolveDetailUri(result.Target)?.ToString(),
                document = result.Document
            });
        }
    }
}
