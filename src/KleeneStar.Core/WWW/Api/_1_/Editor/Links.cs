using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebFragment.Object;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;
using WebExpress.WebCore.WebUri;
using WebExpress.WebIndex.Queries;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WWW.Api._1_.Editor
{
    /// <summary>
    /// The link targets the editor's link dialog offers on its <i>From the application</i> page
    /// (WebExpress's <c>panels/webexpress.webapp.panel.editor.link.js</c>): the attachments of the edited
    /// object (<c>?object={key or id}</c>) and the objects the author may open, so linking an issue or a page is picking it rather than pasting its
    /// address.
    /// </summary>
    /// <remarks>
    /// <c>GET</c> without a search answers the author's recently used objects, <c>GET ?q=</c>
    /// the objects whose key or summary contains the text - the key because that is what a
    /// person pastes from a ticket mail, the summary because that is what they remember. Every
    /// read goes through <c>ObjectManager</c>, so the list is narrowed by the author's
    /// permissions and security levels like every other list; a link in a document still
    /// leads every reader to the object's own page, which asks again. The shape is the one the
    /// framework's library reads: <c>{ items: [{ uri, title, description }] }</c>. Editors
    /// name the endpoint through <see cref="EditorLinkLibrary"/>.
    /// <para>
    /// The address of an attachment carries its file name as <c>name</c>: the framework's file
    /// preview tells what a link holds by it and shows the document when the link is clicked.
    /// A PDF and a picture point to the preview resource, which serves them in place; every
    /// other file points to the download.
    /// </para>
    /// </remarks>
    [Title("kleenestar.core:editor.links.api.title")]
    [Cache]
    public sealed class Links : IRestApi
    {
        /// <summary>
        /// The number of recently used objects offered before anything is typed.
        /// </summary>
        public const int MaxRecent = 20;

        /// <summary>
        /// The number of matches answered to a search.
        /// </summary>
        public const int MaxMatches = 50;

        private static readonly JsonSerializerOptions _jsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Links()
        {
        }

        /// <summary>
        /// Answers the link targets for the search the request carries.
        /// </summary>
        /// <param name="request">The incoming request.</param>
        /// <returns>The link targets as json.</returns>
        [Method(RequestMethod.GET)]
        public IResponse Get(IRequest request)
        {
            var search = request?.GetParameter("q")?.Value?.Trim();

            var items = Attachments(search, request?.GetParameter("object")?.Value)
                .Concat(Candidates(search, request).Select(Project))
                .Where(x => x is not null)
                .ToArray();

            return new ResponseOK
            {
                Content = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { items }, _jsonOptions))
            }
                .AddHeaderContentType("application/json");
        }

        /// <summary>
        /// Returns the files attached to the edited object, each in its latest version.
        /// </summary>
        /// <param name="search">The text typed, or blank.</param>
        /// <param name="object">The key or id of the edited object, or blank.</param>
        /// <returns>The link targets; empty without a visible object.</returns>
        private static IEnumerable<object> Attachments(string search, string @object)
        {
            if (string.IsNullOrWhiteSpace(@object))
            {
                return [];
            }

            var entity = Guid.TryParse(@object, out var id)
                ? CoreHub.ObjectManager.GetObject(id)
                : CoreHub.ObjectManager.GetObjectByKey(@object);

            if (entity is null)
            {
                return [];
            }

            return AttachmentProjection.GroupVersions(CoreHub.AttachmentManager.GetAttachments(entity.Id))
                .Select(versions => versions[^1])
                .Where(x => !string.IsNullOrWhiteSpace(x.FileName)
                    && (string.IsNullOrWhiteSpace(search) || x.FileName.Contains(search, StringComparison.OrdinalIgnoreCase)))
                .Select(ProjectAttachment);
        }

        /// <summary>
        /// Projects an attachment onto a link target titled with its file name.
        /// </summary>
        /// <param name="attachment">The attachment.</param>
        /// <returns>The target, or <see langword="null"/> where the file has no address.</returns>
        private static object ProjectAttachment(Attachment attachment)
        {
            var shown = attachment.FileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)
                ? CoreHub.GetUri<global::KleeneStar.Core.WWW.Attachments.Preview>()?.Add(new UriQuery("id", attachment.Id.ToString()))
                : AttachmentProjection.ResolvePreviewUri(attachment) ?? AttachmentProjection.ResolveDownloadUri(attachment.Id);

            // the query of an address is taken as it is, so the name is escaped here
            var uri = Media.LocalPath(shown?.Add(new UriQuery("name", System.Uri.EscapeDataString(attachment.FileName))).ToString());

            return uri is null
                ? null
                : new { uri, title = attachment.FileName, description = attachment.Description ?? string.Empty };
        }

        /// <summary>
        /// Returns the objects offered for a search.
        /// </summary>
        /// <param name="search">The text typed, or blank.</param>
        /// <param name="request">The request naming the author.</param>
        /// <returns>The objects.</returns>
        public static IEnumerable<ObjectEntity> Candidates(string search, IRequest request)
        {
            if (string.IsNullOrWhiteSpace(search))
            {
                var ownerId = CoreHub.SessionManager.GetCurrentIdentityId(request);

                return CoreHub.ObjectManager.GetRecentObjects(ownerId, MaxRecent);
            }

            var query = new Query<ObjectEntity>()
                .WhereContainsIgnoreCase(x => x.Summary, search)
                .Or(new Query<ObjectEntity>().WhereContainsIgnoreCase(x => x.Key, search))
                .WithPaging(0, MaxMatches);

            return CoreHub.ObjectManager.GetObjects(query);
        }

        /// <summary>
        /// Projects an object onto a link target: its page, its key and summary as the title,
        /// and where it lives as the description.
        /// </summary>
        /// <param name="object">The object.</param>
        /// <returns>The target, or <see langword="null"/> when the object has no page.</returns>
        private static object Project(ObjectEntity @object)
        {
            var uri = CoreHub.ObjectKindManager.ResolveDetailUri(@object)?.ToString();

            if (string.IsNullOrWhiteSpace(uri))
            {
                return null;
            }

            var @class = CoreHub.ClassManager.GetClass(@object.ClassId)?.Name;
            var workspace = CoreHub.WorkspaceManager.GetWorkspace(@object.WorkspaceId)?.Name;

            return new
            {
                uri,
                title = string.IsNullOrWhiteSpace(@object.Summary) ? @object.Key : $"{@object.Key} · {@object.Summary}",
                description = string.Join(" · ", new[] { @class, workspace }.Where(x => !string.IsNullOrWhiteSpace(x)))
            };
        }
    }
}
