using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using System;
using System.Globalization;
using System.Linq;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;

namespace KleeneStar.Core.WWW.Api._1_.Editor
{
    /// <summary>
    /// Endpoint of the add-on <c>ks-history</c>: the last changes of a page and who made them
    /// (<see cref="EditorObjectHistory"/>), never what was changed.
    /// </summary>
    /// <remarks>
    /// <c>GET ?object=KB-12&amp;view=changes|contributors&amp;max=</c>. A page whose history the
    /// reader may not read is answered with <c>404</c>, like one that does not exist.
    /// </remarks>
    [Title("kleenestar.core:editor.history.api.title")]
    [Cache]
    public sealed class History : IRestApi
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public History()
        {
        }

        /// <summary>
        /// Answers the rows of a view.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns><c>{ items }</c>.</returns>
        [Method(RequestMethod.GET)]
        public IResponse Get(IRequest request)
        {
            var @object = EditorAddonApi.Object(request, "object");
            var max = EditorAddonApi.Number(request, "max", 10, EditorObjectHistory.MaxRows);

            if (!EditorObjectHistory.MayRead(@object))
            {
                return new ResponseNotFound();
            }

            return EditorAddonApi.Parameter(request, "view") == "contributors"
                ? EditorAddonApi.Json(new
                {
                    items = EditorObjectHistory.Contributors(@object, max).Select(x => new { x.Name, x.Changes, Last = Moment(x.Last) })
                })
                : EditorAddonApi.Json(new
                {
                    items = EditorObjectHistory.Changes(@object, max).Select(x => new
                    {
                        x.Number,
                        Date = Moment(x.Date),
                        Author = x.Author ?? I18N.Translate(request, "kleenestar.core:object.history.author.system"),
                        Type = I18N.Translate(request, x.Type.Text()),
                        Tone = x.Type.Color()?.Replace("wx-selection-", string.Empty),
                        x.Message
                    })
                });
        }

        /// <summary>
        /// Writes a moment in UTC.
        /// </summary>
        /// <param name="value">The moment.</param>
        /// <returns>The text the browser reads as a date.</returns>
        private static string Moment(DateTime value)
        {
            return DateTime.SpecifyKind(value, DateTimeKind.Utc).ToString("o", CultureInfo.InvariantCulture);
        }
    }
}
