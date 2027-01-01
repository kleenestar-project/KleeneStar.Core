using KleeneStar.Core.WebInsight.Reports;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebControl
{
    /// <summary>
    /// The surface of an insight's reports tab: a toolbar to pick the report, the range and the
    /// interval, the chart, and the key figures beneath it.
    /// </summary>
    /// <remarks>
    /// The control renders the toolbar - translated, so the script needs no texts of its own -
    /// and an empty stage; <c>Assets/js/kleenestar.core.insight.reports.js</c> loads the report from the address
    /// in <c>data-uri</c> and draws it with the framework's chart control into the stage. The
    /// tab template is rendered once and copied per tab, so the script initializes every copy it
    /// finds, including the ones the tab control adds later. The picked report is remembered per
    /// reader and insight in the browser.
    /// </remarks>
    public class InsightReportControl : Control
    {
        /// <summary>
        /// Gets or sets the address of the reports endpoint of the insight.
        /// </summary>
        public Func<IRenderControlContext, string> Uri { get; set; }

        /// <summary>
        /// Gets or sets the key the reader's choice is remembered under.
        /// </summary>
        public Func<IRenderControlContext, string> StorageKey { get; set; }

        /// <summary>
        /// Gets or sets the address the insight's objects are exported from as CSV.
        /// </summary>
        public Func<IRenderControlContext, string> ExportUri { get; set; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The id of the control.</param>
        public InsightReportControl(string id = null)
            : base(id)
        {
        }

        /// <summary>
        /// Renders the control as an HTML node.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree.</param>
        /// <returns>The HTML node.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            string T(string key) => I18N.Translate(renderContext, key);
            var export = ExportUri?.Invoke(renderContext);

            var toolbar = HtmlNodes.Div("ks-insight-reports-toolbar",
                Picker(T("kleenestar.core:insight.report.picker.report"), null, "ks-insight-reports-report", null,
                    InsightReports.Keys.Select(x => (x, T(InsightReports.TitleKey(x))))),
                Picker(T("kleenestar.core:insight.report.picker.range"), "ks-insight-reports-period", "ks-insight-reports-range", "90",
                    new[] { "30", "90", "180", "365" }.Select(x => (x, T($"kleenestar.core:insight.report.range.{x}")))),
                Picker(T("kleenestar.core:insight.report.picker.interval"), "ks-insight-reports-period", "ks-insight-reports-interval", "week",
                    new[] { "day", "week", "month" }.Select(x => (x, T($"kleenestar.core:insight.report.interval.{x}")))),
                Picker(T("kleenestar.core:insight.report.picker.sprints"), "ks-insight-reports-sprints", "ks-insight-reports-sprintcount", "8",
                    new[] { "4", "8", "12", "24" }.Select(x => (x, x))).With("hidden"),
                HtmlNodes.Span("ks-insight-reports-downloads",
                    HtmlNodes.Link("ks-insight-reports-csv", null, HtmlNodes.Text(T("kleenestar.core:insight.report.download.report"))).With("download"),
                    string.IsNullOrEmpty(export)
                        ? null
                        : HtmlNodes.Link("ks-insight-reports-export", export, HtmlNodes.Text(T("kleenestar.core:insight.report.download.objects"))).With("download")));

            return HtmlNodes.Div("ks-insight-reports wx-kleenestar-insightreports",
                    toolbar,
                    HtmlNodes.Paragraph("ks-insight-reports-description"),
                    HtmlNodes.Div("ks-insight-reports-stage",
                        HtmlNodes.Div("ks-insight-reports-chart"),
                        HtmlNodes.Div("ks-insight-reports-empty", HtmlNodes.Text(T("kleenestar.core:insight.report.empty"))).With("hidden"),
                        HtmlNodes.Div("ks-insight-reports-error", HtmlNodes.Text(T("kleenestar.core:insight.report.error"))).With("hidden")),
                    HtmlNodes.Paragraph("ks-insight-reports-notice").With("hidden"),
                    new HtmlElementTextContentDl() { Class = "ks-insight-reports-summary" })
                .With("data-uri", Uri?.Invoke(renderContext))
                .With("data-storage", StorageKey?.Invoke(renderContext));
        }

        /// <summary>
        /// Returns a labelled choice of the toolbar. The script draws the searchable selection in
        /// the place rendered here, which carries the entries.
        /// </summary>
        /// <param name="label">The label.</param>
        /// <param name="css">Further classes of the field, or null.</param>
        /// <param name="selectCss">The class the script finds the choice by.</param>
        /// <param name="selected">The value chosen at first, or null for the first one.</param>
        /// <param name="options">The values with their texts.</param>
        /// <returns>The field.</returns>
        private static HtmlElement Picker(string label, string css, string selectCss, string selected, IEnumerable<(string Value, string Text)> options)
        {
            var choices = options.ToList();
            var place = HtmlNodes.Div(selectCss)
                .With("data-label", label)
                .With("data-value", selected ?? choices.FirstOrDefault().Value)
                .With("data-choices", JsonSerializer.Serialize(choices.Select(x => new { value = x.Value, text = x.Text })));

            return HtmlNodes.Div(Css.Concatenate("ks-insight-reports-field", css), HtmlNodes.Span(null, HtmlNodes.Text(label)), place);
        }
    }
}
