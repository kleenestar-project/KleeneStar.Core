using KleeneStar.Core.WebRestApi;
using Microsoft.Net.Http.Headers;
using System;
using System.IO;
using WebExpress.WebApp.WebScope;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebResource;

namespace KleeneStar.Core.WWW.Attachments
{
    /// <summary>
    /// Serves an attachment for display (<c>/attachments/preview?id={guid}</c>): the picture the
    /// attachment card shows in place of the file glyph, and the pictures and PDF files a text
    /// shows or links to and the file preview opens.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The sibling <see cref="Download"/> hands a file over to be saved, under its stored type
    /// and as an attachment. A preview is drawn by the page instead, which needs the type the
    /// payload really has: the server sends <c>nosniff</c>, and imported pictures are stored as
    /// <c>application/octet-stream</c>, which a browser would refuse to draw. The type is
    /// therefore read from the payload (<see cref="AttachmentImage"/>, or the PDF signature),
    /// and a payload that is neither a raster picture nor a PDF is answered as not found - the
    /// resource never serves a script, markup or an SVG inline.
    /// </para>
    /// <para>
    /// A file is as visible as the object it hangs on, as for the download - and, here only, as
    /// the text it stands in where a plugin shows that text to somebody who may not open the
    /// object (<see cref="WebPermission.IAttachmentAudience"/>: the customer portal). The payload
    /// of an attachment is written once (a changed file is a new version with an id of its own),
    /// so the browser may keep the picture, privately, because the answer depends on who asks.
    /// It keeps it for an hour only: a reader who loses access to the object should not go on
    /// seeing its pictures much longer than its page, and a list of photographs scrolled through
    /// again within the hour is still not loaded twice.
    /// </para>
    /// </remarks>
    [Scope<IScopeGeneral>]
    public sealed class Preview : ResourceBinary
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="resourceContext">The context of the resource.</param>
        public Preview(IResourceContext resourceContext)
            : base(resourceContext)
        {
        }

        /// <summary>
        /// Processing of the resource. Resolves the attachment by its <c>id</c> query parameter
        /// and returns its picture or PDF, or <see cref="ResponseNotFound"/> when the id is missing
        /// or invalid, the attachment or its object is not visible, or the payload is neither.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The response.</returns>
        public override IResponse Process(IRequest request)
        {
            if (!Guid.TryParse(request?.GetParameter("id")?.Value, out var id))
            {
                return new ResponseNotFound();
            }

            var attachment = CoreHub.AttachmentManager.GetAttachment(id);

            if (!CoreHub.AttachmentManager.ReachesCaller(attachment))
            {
                return new ResponseNotFound();
            }

            var contentType = AttachmentImage.ContentType(attachment.Content)
                ?? (attachment.Content.AsSpan().StartsWith("%PDF-"u8) ? "application/pdf" : null);

            if (contentType is null)
            {
                return new ResponseNotFound();
            }

            Data = attachment.Content;

            var response = base.Process(request);
            response.Header.ContentType = contentType;
            var fileName = Path.GetFileName(attachment.FileName?.Replace('\\', '/'));
            var disposition = new ContentDispositionHeaderValue("inline");
            disposition.SetHttpFileName(string.IsNullOrWhiteSpace(fileName) ? "preview" : fileName);
            response.Header.ContentDisposition = disposition.ToString();
            response.Header.CacheControl = "private, max-age=3600";

            return response;
        }
    }
}
