using KleeneStar.Core.WebRestApi;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;

namespace KleeneStar.Core.WWW.Api._1_.Editor
{
    /// <summary>
    /// What an author can choose in the settings of an editor add-on, found by a search
    /// (<see cref="EditorChoices"/>).
    /// </summary>
    /// <remarks>
    /// <c>GET ?of=object|page|column&amp;q=&amp;value=&amp;wql=&amp;object=</c>. <c>value</c> is what is
    /// chosen already and is named in every answer, <c>wql</c> is the statement whose objects the
    /// columns belong to, <c>object</c> is the page the add-on stands on. Without <c>q</c> the first
    /// entries are answered.
    /// </remarks>
    [Title("kleenestar.core:editor.choices.api.title")]
    [Cache]
    public sealed class Choices : IRestApi
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Choices()
        {
        }

        /// <summary>
        /// Answers the entries.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns><c>{ items: [{ value, text, image, group }] }</c>, or 400 for something that
        /// cannot be chosen.</returns>
        [Method(RequestMethod.GET)]
        public IResponse Get(IRequest request)
        {
            var query = new EditorChoiceQuery
            (
                Search: EditorAddonApi.Parameter(request, "q"),
                Value: EditorAddonApi.Parameter(request, "value"),
                Wql: EditorAddonApi.Parameter(request, "wql"),
                Object: EditorAddonApi.Parameter(request, "object")
            );
            var items = EditorAddonApi.Parameter(request, "of") switch
            {
                "object" => EditorChoices.Objects(query, CoreHub.SessionManager.GetCurrentIdentityId(request)),
                "page" => EditorChoices.Objects(query, CoreHub.SessionManager.GetCurrentIdentityId(request), pages: true),
                "column" => EditorChoices.Columns(query, request),
                _ => null
            };

            return items is null ? new ResponseBadRequest() : EditorAddonApi.Json(new { items });
        }
    }
}
