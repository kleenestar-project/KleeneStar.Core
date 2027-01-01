using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebDashboard.Widgets;
using KleeneStar.Core.WebFragment.Object;
using KleeneStar.Core.WebRestApi;
using System;
using System.Globalization;
using System.Linq;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;

namespace KleeneStar.Core.WWW.Api._1_.Editor
{
    using static global::KleeneStar.Core.WebRestApi.EditorAddonApi;
    /// <summary>
    /// The objects the editor's KleeneStar add-ons show (<c>Assets/js/editor/addons/*.js</c>):
    /// one object by key (object reference), the documents below a document (child pages), or
    /// the objects a filter selects (object list and figure).
    /// </summary>
    /// <remarks>
    /// An add-on stores only its settings in the document; what it shows is read here every
    /// time the document is opened, so a list in a page is as current as the issue it names.
    /// Every read goes through <c>ObjectManager</c> (<see cref="EditorObjectQuery"/>), so the
    /// answer is narrowed by the reader's permissions and security levels, and an object the
    /// reader may not open is answered as not found rather than described.
    /// <para>
    /// <c>GET ?key=SD-12</c> - one object. <c>GET ?parent=SD-9&amp;depth=&amp;max=</c> (key or id) -
    /// the pages below it, by default its children alone.
    /// <c>GET ?wql=&amp;max=&amp;hierarchy=1&amp;columns=Priority,Owner</c> - a filter. A WQL statement
    /// that does not parse is refused with 400 and the parser's reason. <c>workspace</c>,
    /// <c>class</c>, <c>kind</c>, <c>state=open|done</c> and <c>mine=1</c> narrow it further, as
    /// documents written before the statement was the whole filter do. <c>newest=1</c> puts the
    /// objects created last first.
    /// </para>
    /// <para>
    /// With <c>tiles=1</c> every object also tells what a tile shows of it
    /// (<see cref="EditorObjectTile"/>).
    /// </para>
    /// </remarks>
    [Title("kleenestar.core:editor.addon.api.title")]
    [Cache]
    public sealed class Objects : IRestApi
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Objects()
        {
        }

        /// <summary>
        /// Answers the objects the request asks for.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The objects as json.</returns>
        [Method(RequestMethod.GET)]
        public IResponse Get(IRequest request)
        {
            var tiles = Parameter(request, "tiles") is "1" or "true";
            var key = Parameter(request, "key");

            if (key is not null)
            {
                var @object = CoreHub.ObjectManager.GetObjectByKey(key);

                return @object is null
                    ? Json(new { items = Array.Empty<object>(), total = 0, truncated = false })
                    : Json(new { items = new[] { Project(new EditorObjectItem(@object, Category(@object)), request, description: true) }, total = 1, truncated = false });
            }

            var parent = Parameter(request, "parent");

            if (parent is not null)
            {
                var children = EditorObjectQuery.Children(EditorAddonApi.Find(parent), Number(request, "max", 10, EditorObjectQuery.MaxChildren), Number(request, "depth", 1, EditorObjectQuery.MaxDepth));

                return Json(new
                {
                    items = children.Items.Select(x => Project(x, request, tile: tiles)).ToArray(),
                    total = children.Total,
                    truncated = children.Truncated
                });
            }

            var related = Parameter(request, "related");

            if (related is not null)
            {
                var pages = EditorRelatedPages.Find(EditorAddonApi.Find(related), Number(request, "max", EditorRelatedPages.DefaultMax, EditorObjectQuery.MaxItems));

                return Json(new
                {
                    items = pages.Select(x => Project(new EditorObjectItem(x, null), request, tile: tiles)).ToArray(),
                    total = pages.Count,
                    truncated = false
                });
            }

            var wql = Parameter(request, "wql");

            if (!EditorObjectQuery.TryValidate(wql, out var error))
            {
                // the parser answers an i18n key; the author reads the sentence
                return Refuse(I18N.Translate(request, error));
            }

            var filter = new EditorObjectFilter
            (
                Workspace: Parameter(request, "workspace"),
                Class: Parameter(request, "class"),
                Kind: Parameter(request, "kind"),
                State: Parameter(request, "state"),
                Mine: Parameter(request, "mine") is "1" or "true",
                Wql: wql,
                Max: Number(request, "max", 10, EditorObjectQuery.MaxItems),
                Hierarchy: Parameter(request, "hierarchy") is "1" or "true",
                Newest: Parameter(request, "newest") is "1" or "true"
            );

            var result = EditorObjectQuery.Run(filter, CoreHub.SessionManager.GetCurrentIdentityId(request));
            var columns = Parameter(request, "columns") is { } names
                ? new EditorObjectColumns(names, [.. result.Items.Select(x => x.Object)], request)
                : null;

            return Json(new
            {
                items = result.Items.Select(x => Project(x, request, columns, tile: tiles)).ToArray(),
                total = result.Total,
                truncated = result.Truncated,
                columns = columns?.Columns
            });
        }

        /// <summary>
        /// Projects an object onto what an add-on shows of it.
        /// </summary>
        /// <param name="item">The object.</param>
        /// <param name="request">The request.</param>
        /// <param name="columns">The columns the author chose, or <see langword="null"/>.</param>
        /// <param name="description">Whether the opening of the description is told.</param>
        /// <param name="tile">Whether what a tile shows is told.</param>
        private static object Project(EditorObjectItem item, IRequest request, EditorObjectColumns columns = null, bool description = false, bool tile = false)
        {
            var @object = item.Object;
            var category = item.Category;
            var face = tile ? EditorObjectTile.Of(@object) : null;

            return new
            {
                key = @object.Key,
                summary = @object.Summary,
                description = description ? ObjectWidgetText.Shorten(ProseText.ToPlainText(@object.Description)) : face?.Text,
                image = face?.Image,
                uri = CoreHub.ObjectKindManager.ResolveDetailUri(@object)?.ToString(),
                icon = ObjectIcon.Uri(@object),
                kind = @object.Kind,
                workspace = CoreHub.WorkspaceManager.GetWorkspace(@object.WorkspaceId)?.Name,
                updated = @object.Updated.ToString("o", CultureInfo.InvariantCulture),
                created = face?.Created,
                creator = face?.Creator,
                state = category is null ? null : new
                {
                    label = ObjectBoardProjection.CategoryLabel(category),
                    tone = EditorObjectColumns.Tone(category)
                },
                depth = item.Depth,
                context = item.Context,
                cells = columns?.CellsOf(item)
            };
        }

        /// <summary>
        /// Resolves the status category of a single object.
        /// </summary>
        private static Model.Entities.StatusCategory Category(Model.Entities.Object @object)
        {
            var @class = CoreHub.ClassManager.GetClass(@object.ClassId);
            var context = @class is null ? null : ObjectBoardProjection.BuildClassContext(@class);
            var categories = CoreHub.StatusManager
                .GetStatusCategories(new WebExpress.WebIndex.Queries.Query<Model.Entities.StatusCategory>())
                .ToDictionary(x => x.Id);

            return ObjectBoardProjection.ResolveCategory(@object.Id, context, categories);
        }
    }
}
