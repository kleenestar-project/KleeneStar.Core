using KleeneStar.Core.WebAttribute;
using KleeneStar.Core.WebPermissions;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebParameter;
using WebExpress.WebCore.WebRestApi;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WWW.Api._1_.Editor
{
    /// <summary>
    /// The pictures of one object, which the editor's image dialog offers
    /// (<c>/api/1/editor/media?object={key or id}</c>). <c>GET</c> lists them, <c>POST</c> attaches
    /// an uploaded picture to the object; the same address serves as the editor's image library
    /// and as its upload service.
    /// </summary>
    /// <remarks>
    /// The pictures are the object's attachments, so they are as visible as the object and show
    /// up on its attachment card. A picture is inserted at the address of its preview, which
    /// serves raster images only. An upload never continues the version chain of an existing
    /// file: a pasted picture is always called <c>image.png</c>, and a library that shows one
    /// entry per name would hide the pictures a document already uses. The add-on
    /// <c>ks-attachments</c> reads the same list; a detail page names its object by id.
    /// </remarks>
    [Title("kleenestar.core:editor.media.api.title")]
    [WriteScope(AccessTokenScope.WriteTickets)]
    public sealed class Media : IRestApi
    {
        /// <summary>
        /// The largest picture accepted, in bytes.
        /// </summary>
        public const int MaxBytes = 10 * 1024 * 1024;

        private static readonly JsonSerializerOptions _jsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Media()
        {
        }

        /// <summary>
        /// Lists the pictures of the object, the latest first.
        /// </summary>
        /// <param name="request">The incoming request.</param>
        /// <returns>The pictures as json, or not found when the object is not visible.</returns>
        [Method(RequestMethod.GET)]
        public IResponse Get(IRequest request)
        {
            var @object = ResolveObject(request);

            if (@object is null)
            {
                return new ResponseNotFound();
            }

            var search = request.GetParameter("q")?.Value?.Trim();

            var items = CoreHub.AttachmentManager.GetAttachments(@object.Id)
                .Where(AttachmentProjection.IsPicture)
                .Where(x => string.IsNullOrEmpty(search)
                    || (x.FileName?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (x.Description?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false))
                .OrderByDescending(x => x.Created)
                .Select(x => Project(x, request))
                .Where(x => x is not null)
                .ToArray();

            return Json(new { items });
        }

        /// <summary>
        /// Attaches the uploaded picture to the object.
        /// </summary>
        /// <param name="request">The request carrying the picture as a multipart file.</param>
        /// <returns>The stored picture as json.</returns>
        [Method(RequestMethod.POST)]
        public IResponse Create(IRequest request)
        {
            var @object = ResolveObject(request);

            if (@object is null)
            {
                return new ResponseNotFound();
            }

            if (!ContentAuthorization.MayWrite(@object, request, typeof(ObjectAttachPermission)))
            {
                return new ResponseForbidden();
            }

            var file = (request as Request)?.Parameters.OfType<ParameterFile>().FirstOrDefault();

            if (file?.Data is not { Length: > 0 } data)
            {
                return new ResponseBadRequest();
            }

            if (data.Length > MaxBytes)
            {
                return new ResponsePayloadTooLarge();
            }

            // the payload decides, not the name or the type the client claims
            var contentType = AttachmentImage.ContentType(data);

            if (contentType is null)
            {
                return new ResponseBadRequest();
            }

            var identityId = CoreHub.SessionManager.GetCurrentIdentityId(request);
            var attachment = CoreHub.AttachmentManager.Add
            (
                @object.Id,
                UniqueName(@object.Id, file.Value),
                contentType,
                data,
                null,
                identityId == Guid.Empty ? null : identityId
            );

            var item = attachment is null ? null : Project(attachment, request);

            return item is null ? new ResponseBadRequest() : Json(item);
        }

        /// <summary>
        /// Returns a file name no attachment of the object carries yet, numbering the supplied
        /// one where it is taken.
        /// </summary>
        /// <param name="objectId">The object id.</param>
        /// <param name="fileName">The name the client sent.</param>
        /// <returns>The name to store the file under.</returns>
        private static string UniqueName(Guid objectId, string fileName)
        {
            var name = Path.GetFileName(fileName?.Replace('\\', '/'));

            if (string.IsNullOrWhiteSpace(name))
            {
                name = "image";
            }

            var taken = new HashSet<string>
            (
                CoreHub.AttachmentManager.GetAttachments(objectId).Select(x => x.FileName),
                StringComparer.OrdinalIgnoreCase
            );
            var stem = Path.GetFileNameWithoutExtension(name);
            var extension = Path.GetExtension(name);
            var candidate = name;

            for (var number = 2; taken.Contains(candidate); number++)
            {
                candidate = string.Create(CultureInfo.InvariantCulture, $"{stem} ({number}){extension}");
            }

            return candidate;
        }

        /// <summary>
        /// Projects a picture onto the entry the dialog shows.
        /// </summary>
        /// <param name="attachment">The attachment.</param>
        /// <param name="request">The incoming request, which carries the culture.</param>
        /// <returns>The entry, or <see langword="null"/> where the preview has no address.</returns>
        private static object Project(Attachment attachment, IRequest request)
        {
            var uri = LocalPath(AttachmentProjection.ResolvePreviewUri(attachment)?.ToString());
            var culture = request?.Culture ?? CultureInfo.CurrentCulture;

            return uri is null
                ? null
                : new
                {
                    Id = attachment.Id.ToString(),
                    Name = attachment.FileName,
                    Uri = uri,
                    Image = uri,
                    Size = attachment.Size < 1024 * 1024
                        ? string.Format(culture, "{0:0.#} KB", attachment.Size / 1024d)
                        : string.Format(culture, "{0:0.#} MB", attachment.Size / (1024d * 1024d)),
                    Date = attachment.Created.ToLocalTime().ToString("d", culture),
                    attachment.Description
                };
        }

        /// <summary>
        /// Reduces an address of this site to its path. The address is stored in the document,
        /// which must keep showing the picture when the site is reached under another host name.
        /// </summary>
        /// <param name="uri">The address the sitemap resolved.</param>
        /// <returns>The path with its query, or <see langword="null"/>.</returns>
        internal static string LocalPath(string uri)
        {
            return System.Uri.TryCreate(uri, UriKind.Absolute, out var absolute) && absolute.Scheme.StartsWith("http", StringComparison.Ordinal)
                ? absolute.PathAndQuery
                : uri;
        }

        /// <summary>
        /// Resolves the object the request names, narrowed by what the reader may see.
        /// </summary>
        /// <param name="request">The incoming request.</param>
        /// <returns>The object, or <see langword="null"/>.</returns>
        private static ObjectEntity ResolveObject(IRequest request)
        {
            var key = request?.GetParameter("object")?.Value;

            if (string.IsNullOrWhiteSpace(key))
            {
                return null;
            }

            return Guid.TryParse(key, out var id)
                ? CoreHub.ObjectManager.GetObject(id)
                : CoreHub.ObjectManager.GetObjectByKey(key);
        }

        /// <summary>
        /// Creates a json response.
        /// </summary>
        /// <param name="data">The payload.</param>
        /// <returns>The response.</returns>
        private static IResponse Json(object data)
        {
            return new ResponseOK
            {
                Content = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(data, _jsonOptions))
            }
                .AddHeaderContentType("application/json");
        }
    }
}
