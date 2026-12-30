using System;
using System.Collections.Generic;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebUI.WebPdf;
using WebExpress.WebUI.WebPdf.Element;

namespace KleeneStar.Core.WebReport.Formats
{
    /// <summary>
    /// The editor add-on <c>ks-orientation</c> on paper: its content stands on landscape pages, or on
    /// portrait ones when its property <c>orientation</c> says so. The text around it keeps the
    /// orientation of the document.
    /// </summary>
    [Name("ks-orientation")]
    public sealed class OrientationPdfAddon : IPdfPlugin
    {
        /// <summary>
        /// Returns the content on pages of its orientation.
        /// </summary>
        /// <param name="element">The add-on with its content.</param>
        /// <returns>The blocks of the PDF.</returns>
        public IEnumerable<PdfBlockElement> ConvertBlock(PdfBlockElementPlugin element)
        {
            var portrait = element.Parameters.TryGetValue("orientation", out var orientation)
                && string.Equals(orientation?.Trim(), "portrait", StringComparison.OrdinalIgnoreCase);

            return [new PdfBlockElementOrientation(!portrait, element.Content)];
        }
    }
}
