using KleeneStar.Core.WebFragment.Search;
using KleeneStar.Core.WebQuickfilter;
using KleeneStar.Core.WebRestApi;
using System.Linq;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;

namespace KleeneStar.Core.WWW.Api._1_.Editor
{
    /// <summary>
    /// Endpoint of the add-on <c>ks-labels</c>: the labels of a workspace with the search for each
    /// (<see cref="ObjectLabels"/>).
    /// </summary>
    /// <remarks>
    /// <c>GET ?workspace=KB&amp;object=&amp;sort=name|recent&amp;max=</c>; without a workspace that of
    /// the object. Only the objects the reader may read are counted.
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
            var workspace = EditorAddonApi.Workspace(request);
            var labels = workspace is null
                ? []
                : ObjectLabels.Read(workspace.Id, recent: EditorAddonApi.Parameter(request, "sort") == "recent");
            var search = CoreHub.GetUri<global::KleeneStar.Core.WWW.Search.Index>();

            return EditorAddonApi.Json(new
            {
                items = labels.Take(EditorAddonApi.Number(request, "max", 50, MaxLabels)).Select(x => new
                {
                    x.Name,
                    x.Count,
                    uri = search?.Add(SavedSearchRun.WqlQuery(WqlLabel.Condition(x.Name, workspace.Key))).ToString()
                }),
                total = labels.Count
            });
        }
    }
}
