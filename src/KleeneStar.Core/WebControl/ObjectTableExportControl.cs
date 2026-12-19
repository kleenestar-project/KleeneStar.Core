using KleeneStar.Core.WebReport;
using System;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebCore.WebUri;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebControl
{
    /// <summary>
    /// The export menu of an object table: one dropdown button <em>Export</em> offering its rows
    /// as CSV and as an Excel workbook.
    /// </summary>
    /// <remarks>
    /// The rows are those the shown view - the table or the list beside it - lists at the
    /// moment of the click: its search, chips, hierarchy path and order, across every page,
    /// with the columns the user has shown in the table. That state lives in the browser, so
    /// the address is completed on the click by <c>kleenestar.core.table.export.js</c>: it reads
    /// the query of the view and asks the table's own endpoint for <c>export=csv</c> or <c>export=xlsx</c>
    /// (<see cref="WebRestApi.RestApiObjectKindTable"/>). Without that script the entries fall
    /// back to the endpoint address rendered here, which exports the unfiltered table. The menu
    /// itself is WebExpress's <see cref="ControlDropdown"/>.
    /// </remarks>
    public class ObjectTableExportControl : Control
    {
        /// <summary>
        /// Gets or sets the address of the table endpoint, the fallback of the entries.
        /// </summary>
        public Func<IRenderControlContext, string> Uri { get; set; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The id of the control.</param>
        public ObjectTableExportControl(string id = null)
            : base(id)
        {
        }

        /// <summary>
        /// Converts the control to an HTML representation.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <returns>An HTML node representing the rendered control.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            var uri = Uri?.Invoke(renderContext);

            var dropdown = new ControlDropdown
            (
                string.IsNullOrWhiteSpace(Id) ? null : $"{Id}-menu",
                Entry(uri, TableExport.Csv, new IconFileCsv(), "kleenestar.core:view.table.export.csv"),
                Entry(uri, TableExport.Xlsx, new IconFileExcel(), "kleenestar.core:view.table.export.xlsx")
            )
            {
                Text = _ => "kleenestar.core:view.table.export.label",
                Tooltip = _ => "kleenestar.core:view.table.export.tooltip",
                Icon = _ => new IconFileExport(),
                Color = _ => new PropertyColorButton(TypeColorButton.Secondary),
                Outline = _ => true,
                Size = _ => TypeSizeButton.Small,
                Toggle = _ => TypeToggleDropdown.Toggle,
                AlignmentMenu = _ => TypeAlignmentDropdownMenu.Right
            };

            return new HtmlElementTextContentDiv(dropdown.Render(renderContext, visualTree))
            {
                Id = Id,
                Class = Css.Concatenate("wx-kleenestar-table-export", "ks-table-export", GetClasses(renderContext))
            };
        }

        /// <summary>
        /// Builds the menu entry of one format.
        /// </summary>
        /// <param name="uri">The address of the table endpoint.</param>
        /// <param name="format">The format.</param>
        /// <param name="icon">The icon.</param>
        /// <param name="label">The key of the label; the tooltip is its <c>.tooltip</c> key.</param>
        /// <returns>The entry.</returns>
        private static ControlDropdownItemLink Entry(string uri, string format, IIcon icon, string label)
        {
            var href = string.IsNullOrWhiteSpace(uri)
                ? null
                : $"{uri}{(uri.Contains('?') ? '&' : '?')}{TableExport.Parameter}={format}";

            return new ControlDropdownItemLink
            {
                Text = _ => label,
                Tooltip = _ => label + ".tooltip",
                Icon = _ => icon,
                Uri = _ => href is null ? null : new UriEndpoint(href)
            };
        }
    }
}
