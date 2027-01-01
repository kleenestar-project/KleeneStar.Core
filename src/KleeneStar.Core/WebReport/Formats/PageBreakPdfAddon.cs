using System.Collections.Generic;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebUI.WebPdf;
using WebExpress.WebUI.WebPdf.Element;

namespace KleeneStar.Core.WebReport.Formats
{
    /// <summary>
    /// The editor add-on <c>ks-pagebreak</c> on paper: what follows it begins on a new page.
    /// </summary>
    [Name("ks-pagebreak")]
    public sealed class PageBreakPdfAddon : IPdfPlugin
    {
        /// <summary>
        /// Returns the page break.
        /// </summary>
        /// <param name="element">The add-on.</param>
        /// <returns>The blocks of the PDF.</returns>
        public IEnumerable<PdfBlockElement> ConvertBlock(PdfBlockElementPlugin element)
        {
            return [new PdfBlockElementPageBreak()];
        }
    }
}
