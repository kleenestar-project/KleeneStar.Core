using KleeneStar.Core.WebRestApi;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;

namespace KleeneStar.Core.WWW.Api._1_.Editor
{
    /// <summary>
    /// Endpoint of the add-on <c>ks-gantt</c>: the plan of the objects a filter selects
    /// (<see cref="EditorObjectPlan"/>). It answers only; nothing can be moved through it.
    /// </summary>
    /// <remarks>
    /// <c>GET ?wql=</c>. A WQL statement that does not parse is refused with 400 and the parser's
    /// reason. <c>workspace</c> and <c>kind</c> narrow it further, as documents written before the
    /// statement was the whole filter do.
    /// </remarks>
    [Title("kleenestar.core:editor.plan.api.title")]
    [Cache]
    public sealed class Plan : IRestApi
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Plan()
        {
        }

        /// <summary>
        /// Answers the plan.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns><c>{ tasks, links, calendar, undated, truncated }</c>.</returns>
        [Method(RequestMethod.GET)]
        public IResponse Get(IRequest request)
        {
            var wql = EditorAddonApi.Parameter(request, "wql");

            if (EditorAddonApi.RefuseInvalid(request, wql) is { } refusal)
            {
                return refusal;
            }

            var filter = new EditorObjectFilter(EditorAddonApi.Parameter(request, "workspace"), Kind: EditorAddonApi.Parameter(request, "kind"), Wql: wql);

            return EditorAddonApi.Json(EditorObjectPlan.Read(filter, CoreHub.SessionManager.GetCurrentIdentityId(request)));
        }
    }
}
