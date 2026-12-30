using KleeneStar.Core.WebFragment.Search;
using KleeneStar.Core.WebQuickfilter;
using KleeneStar.Core.WebRestApi;
using System.Linq;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;
using WebExpress.WebIndex.Wql;

namespace KleeneStar.Core.WWW.Api._1_.Editor
{
    /// <summary>
    /// Endpoint of the add-on <c>ks-labels</c>: the labels of the objects a filter selects, or of a
    /// workspace, with the search for each (<see cref="ObjectLabels"/>).
    /// </summary>
    /// <remarks>
    /// <c>GET ?wql=&amp;object=&amp;sort=name|recent&amp;max=</c>; without a WQL statement the labels of the
    /// workspace of the object. <c>workspace</c> names another one, as documents written before
    /// the statement do. A statement that does not parse is refused with 400 and the parser's
    /// reason. Only the objects the reader may read are counted.
    /// </remarks>
    [Title("kleenestar.core:editor.labels.api.title")]
    [Cache]
    public sealed class Labels : IRestApi
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Labels()
        {
        }

        /// <summary>
        /// The most labels answered.
        /// </summary>
        private const int MaxLabels = 200;

        /// <summary>
        /// Answers the labels.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns><c>{ items: [{ name, count, uri }], total }</c>.</returns>
        [Method(RequestMethod.GET)]
        public IResponse Get(IRequest request)
        {
            var wql = EditorAddonApi.Parameter(request, "wql");

            if (EditorAddonApi.RefuseInvalid(request, wql) is { } refusal)
            {
                return refusal;
            }

            var statement = wql is null ? null : WqlWithin.CreateParser<Model.Entities.Object>().Parse(wql);
            var workspace = wql is null ? EditorAddonApi.Workspace(request) : null;
            var recent = EditorAddonApi.Parameter(request, "sort") == "recent";
            var labels = statement is null
                ? workspace is null ? [] : ObjectLabels.Read(workspace.Id, recent: recent)
                : ObjectLabels.Read(null, recent: recent, selection: EditorObjectQuery.Unpaged(statement.ToQuery(WqlQueryMode.Translatable)));
            var search = CoreHub.GetUri<global::KleeneStar.Core.WWW.Search.Index>();

            return EditorAddonApi.Json(new
            {
                items = labels.Take(EditorAddonApi.Number(request, "max", 50, MaxLabels)).Select(x => new
                {
                    x.Name,
                    x.Count,
                    uri = search?.Add(SavedSearchRun.WqlQuery(statement is null ? WqlLabel.Condition(x.Name, workspace.Key) : WqlLabel.Condition(x.Name, statement))).ToString()
                }),
                total = labels.Count
            });
        }
    }
}
