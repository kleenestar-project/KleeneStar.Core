using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebControl
{
    /// <summary>
    /// The export tab of the workspace transfer settings page: the workspaces as selectable cards
    /// with a filter, what an export holds and what it leaves out, and the download.
    /// </summary>
    /// <remarks>
    /// <c>Assets/js/kleenestar.core.workspace.transfer.export.js</c> (<c>wx-kleenestar-transferexport</c>)
    /// keeps the selection, the count and the download address (<c>data-uri</c> with the ids).
    /// </remarks>
    public class WorkspaceTransferExportControl : Control
    {
        /// <summary>
        /// Returns or sets the address of the transfer endpoint.
        /// </summary>
        public Func<IRenderControlContext, string> Uri { get; set; }

        /// <summary>
        /// Returns or sets the workspaces offered for the export.
        /// </summary>
        public Func<IRenderControlContext, IEnumerable<Workspace>> Workspaces { get; set; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The id of the control.</param>
        public WorkspaceTransferExportControl(string id = null)
            : base(id)
        {
        }

        /// <summary>
        /// Converts the control to HTML.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <returns>The HTML node.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            string T(string key) => WorkspaceTransferMarkup.T(renderContext, key);
            var workspaces = Workspaces?.Invoke(renderContext) ?? [];

            return HtmlNodes.Div("ks-transfer ks-transfer-export wx-kleenestar-transferexport",
                    HtmlNodes.Paragraph("ks-transfer-lede", HtmlNodes.Text(T("export.description"))),

                    // the job comes first: what runs or is ready to download is what the reader looks for
                    WorkspaceTransferMarkup.Job(renderContext, export: true),

                    // the choice
                    HtmlNodes.Div("ks-transfer-toolbar",
                        HtmlNodes.Div("ks-transfer-search",
                            HtmlNodes.Icon("magnifying-glass"),
                            HtmlNodes.Input("form-control form-control-sm ks-transfer-filter", "search")
                                .With("placeholder", T("export.filter"))
                                .With("aria-label", T("export.filter"))),
                        HtmlNodes.Div("ks-transfer-toolbar-actions",
                            HtmlNodes.Button("btn btn-sm btn-link ks-transfer-all", HtmlNodes.Text(T("export.all"))),
                            HtmlNodes.Button("btn btn-sm btn-link ks-transfer-none", HtmlNodes.Text(T("export.none")))),
                        HtmlNodes.Span("ks-transfer-count").With("aria-live", "polite")),
                    HtmlNodes.Div("ks-transfer-grid", workspaces.Select(Card)),
                    HtmlNodes.Paragraph("ks-transfer-empty", HtmlNodes.Text(T("export.nomatch"))).With("hidden"),

                    // the export scope
                    WorkspaceTransferMarkup.Switch("ks-transfer-structureonly", false, T("export.structureonly"), T("export.structureonly.help")),

                    // what travels and what stays
                    HtmlNodes.Div("ks-transfer-scope",
                        HtmlNodes.Div("ks-transfer-scope-col ks-transfer-scope-in",
                            HtmlNodes.Div("ks-transfer-scope-title", HtmlNodes.Icon("circle-check"), HtmlNodes.Text(T("export.included"))),
                            HtmlNodes.Paragraph("ks-transfer-included", HtmlNodes.Text(T("export.included.list")))
                                .With("data-full", T("export.included.list"))
                                .With("data-structure", T("export.structureonly.included"))),
                        HtmlNodes.Div("ks-transfer-scope-col ks-transfer-scope-out",
                            HtmlNodes.Div("ks-transfer-scope-title", HtmlNodes.Icon("circle-minus"), HtmlNodes.Text(T("export.excluded"))),
                            HtmlNodes.Paragraph(null, HtmlNodes.Text(T("export.excluded.list"))))),

                    // the start, the progress and the download
                    HtmlNodes.Div("ks-transfer-actions",
                        HtmlNodes.Button("btn btn-primary ks-transfer-start",
                            HtmlNodes.Icon("file-export"),
                            HtmlNodes.Span(null, HtmlNodes.Text(T("export.button"))),
                            HtmlNodes.Span("badge ks-transfer-badge")),
                        HtmlNodes.Span("ks-transfer-hint", HtmlNodes.Icon("file-zipper"), HtmlNodes.Text(T("export.hint"))),
                        HtmlNodes.Span("ks-transfer-message").With("role", "alert")))
                .With("data-uri", Uri?.Invoke(renderContext))
                .With("data-selected", T("export.selected"))
                .With("data-none", T("error.noselection"))
                .With("data-failed", T("error.request"))
                .With("data-workspaces", T("export.workspaces"));
        }

        /// <summary>
        /// Returns the selectable card of a workspace.
        /// </summary>
        /// <param name="workspace">The workspace.</param>
        /// <returns>The card.</returns>
        private static HtmlElement Card(Workspace workspace)
        {
            var teaser = ProseText.ToPlainText(workspace.Description ?? string.Empty);

            if (teaser.Length > 140)
            {
                teaser = teaser[..140].TrimEnd() + "…";
            }

            return HtmlNodes.Label("ks-transfer-card",
                    HtmlNodes.Input("form-check-input ks-transfer-workspace", "checkbox").With("value", workspace.Id.ToString()).With("checked"),
                    WorkspaceTransferMarkup.Avatar(workspace),
                    HtmlNodes.Span("ks-transfer-card-body",
                        HtmlNodes.Span("ks-transfer-card-title", HtmlNodes.Text(workspace.Name)),
                        HtmlNodes.Span("ks-transfer-card-meta",
                            HtmlNodes.Span("ks-transfer-chip", HtmlNodes.Text(workspace.Key)),
                            workspace.State == default
                                ? null
                                : HtmlNodes.Span("ks-transfer-chip ks-transfer-chip-muted", HtmlNodes.Text(workspace.State.ToString()))),
                        string.IsNullOrWhiteSpace(teaser) ? null : HtmlNodes.Span("ks-transfer-card-teaser", HtmlNodes.Text(teaser))))
                .With("data-search", (workspace.Name + " " + workspace.Key).ToLowerInvariant());
        }
    }

    /// <summary>
    /// The import tab of the workspace transfer settings page: a drop zone for the export file,
    /// the choice to overwrite present workspaces, the check and the import, and the report.
    /// </summary>
    /// <remarks>
    /// <c>Assets/js/kleenestar.core.workspace.transfer.import.js</c> (<c>wx-kleenestar-transferimport</c>)
    /// sends the chosen archive as the body of a POST to <c>data-uri</c> - the framework forms
    /// post no file - only when "Check" or "Import" is pressed, and asks for a confirmation
    /// before an import that may overwrite workspaces.
    /// </remarks>
    public class WorkspaceTransferImportControl : Control
    {
        /// <summary>
        /// Returns or sets the address of the transfer endpoint.
        /// </summary>
        public Func<IRenderControlContext, string> Uri { get; set; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The id of the control.</param>
        public WorkspaceTransferImportControl(string id = null)
            : base(id)
        {
        }

        /// <summary>
        /// Converts the control to HTML.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <returns>The HTML node.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            string T(string key) => WorkspaceTransferMarkup.T(renderContext, key);
            var words = new[]
            {
                "busy.check", "busy.import", "error.request", "error.nofile", "error.notzip", "result.imported", "result.checked",
                "result.new", "result.replaced", "result.skipped", "result.table", "result.rows", "result.written",
                "result.updated", "result.deleted", "result.reused", "result.left", "result.notes", "result.details",
                "confirm.text", "confirm.generic", "confirm.button", "confirm.cancel", "file.size", "result.ready"
            };

            var panel = HtmlNodes.Div("ks-transfer ks-transfer-import wx-kleenestar-transferimport",
                    HtmlNodes.Paragraph("ks-transfer-lede", HtmlNodes.Text(T("import.description"))),

                    // the job and its report come first, as on the export tab
                    WorkspaceTransferMarkup.Job(renderContext, export: false),
                    HtmlNodes.Div("ks-transfer-result").With("aria-live", "polite"),

                    // the file
                    HtmlNodes.Label("ks-transfer-drop",
                            HtmlNodes.Input("ks-transfer-file", "file").With("accept", ".zip,application/zip").With("hidden"),
                            HtmlNodes.Icon("cloud-arrow-up", "ks-transfer-drop-icon"),
                            HtmlNodes.Span("ks-transfer-drop-title", HtmlNodes.Text(T("import.drop"))),
                            HtmlNodes.Span("ks-transfer-drop-hint", HtmlNodes.Text(T("import.drop.hint"))),
                            HtmlNodes.Span("ks-transfer-drop-file",
                                HtmlNodes.Icon("file-zipper"),
                                HtmlNodes.Span("ks-transfer-drop-name"),
                                HtmlNodes.Span("ks-transfer-drop-size")).With("hidden"))
                        .With("tabindex", "0"),

                    // the choice
                    WorkspaceTransferMarkup.Switch("ks-transfer-overwrite", true, T("import.overwrite"), T("import.overwrite.help")),

                    HtmlNodes.Div("ks-transfer-actions",
                        HtmlNodes.Button("btn btn-outline-secondary ks-transfer-check",
                            HtmlNodes.Icon("list-check"),
                            HtmlNodes.Span(null, HtmlNodes.Text(T("import.check")))).With("disabled"),
                        HtmlNodes.Button("btn btn-primary ks-transfer-run",
                            HtmlNodes.Icon("file-import"),
                            HtmlNodes.Span(null, HtmlNodes.Text(T("import.button")))).With("disabled")))
                .With("data-uri", Uri?.Invoke(renderContext));

            foreach (var word in words)
            {
                panel.With("data-" + word.Replace('.', '-'), T(word));
            }

            return panel;
        }
    }

    /// <summary>
    /// What the two tabs of the workspace transfer share.
    /// </summary>
    internal static class WorkspaceTransferMarkup
    {
        /// <summary>
        /// Returns a translated text of the transfer.
        /// </summary>
        /// <param name="renderContext">The context, for the reader's language.</param>
        /// <param name="key">The key below <c>workspace.transfer</c>.</param>
        /// <returns>The text.</returns>
        public static string T(IRenderControlContext renderContext, string key)
        {
            return I18N.Translate(renderContext, "kleenestar.core:workspace.transfer." + key);
        }

        /// <summary>
        /// Returns a switch with its explanation.
        /// </summary>
        /// <param name="name">The id of the switch, which is also the class the script finds it by.</param>
        /// <param name="on">Whether it is on at first.</param>
        /// <param name="label">The label.</param>
        /// <param name="help">The explanation.</param>
        /// <returns>The switch.</returns>
        public static HtmlElement Switch(string name, bool on, string label, string help)
        {
            var input = HtmlNodes.Input("form-check-input " + name, "checkbox").With("role", "switch").With("id", name);

            return HtmlNodes.Div("ks-transfer-option",
                HtmlNodes.Div("form-check form-switch",
                    on ? input.With("checked") : input,
                    HtmlNodes.Label("form-check-label", HtmlNodes.Text(label)).With("for", name)),
                HtmlNodes.Div("ks-transfer-option-help", HtmlNodes.Text(help)));
        }

        /// <summary>
        /// Returns the progress panel of a job: phase, share and bar, and for an export the
        /// download once the file is ready.
        /// </summary>
        /// <param name="renderContext">The context, for the reader's language.</param>
        /// <param name="export">Whether the job is an export.</param>
        /// <returns>The panel.</returns>
        public static HtmlElement Job(IRenderControlContext renderContext, bool export)
        {
            var ready = !export
                ? null
                : HtmlNodes.Div("ks-transfer-job-ready",
                    HtmlNodes.Icon("circle-check", "ks-transfer-job-ready-icon"),
                    HtmlNodes.Span("ks-transfer-job-ready-body",
                        HtmlNodes.Span("ks-transfer-job-ready-title", HtmlNodes.Text(T(renderContext, "result.ready"))),
                        HtmlNodes.Span("ks-transfer-job-ready-meta")),
                    HtmlNodes.Link("btn btn-success ks-transfer-download", "#",
                        HtmlNodes.Icon("download"),
                        HtmlNodes.Span(null, HtmlNodes.Text(T(renderContext, "export.download")))).With("download")).With("hidden");

            return HtmlNodes.Div("ks-transfer-job",
                HtmlNodes.Div("ks-transfer-job-head",
                    HtmlNodes.Span("ks-transfer-job-phase"),
                    HtmlNodes.Span("ks-transfer-job-percent")),
                HtmlNodes.Div("progress ks-transfer-progress",
                        HtmlNodes.Div("progress-bar progress-bar-striped progress-bar-animated ks-transfer-progress-bar").With("style", "width: 0%"))
                    .With("role", "progressbar")
                    .With("aria-valuemin", "0")
                    .With("aria-valuemax", "100")
                    .With("aria-valuenow", "0"),
                ready,
                HtmlNodes.Div("ks-transfer-job-error").With("role", "alert").With("hidden")).With("hidden");
        }

        /// <summary>
        /// Returns the picture of a workspace: its icon, or its key's first letters.
        /// </summary>
        /// <param name="workspace">The workspace.</param>
        /// <returns>The picture.</returns>
        public static HtmlElement Avatar(Workspace workspace)
        {
            var uri = workspace.Icon?.Uri?.ToString();

            if (!string.IsNullOrWhiteSpace(uri))
            {
                return HtmlNodes.Span("ks-transfer-avatar", new HtmlElementMultimediaImg() { Src = uri }.With("alt"));
            }

            var letters = new string((workspace.Key ?? workspace.Name ?? "?").Where(char.IsLetterOrDigit).Take(2).ToArray()).ToUpperInvariant();

            return HtmlNodes.Span("ks-transfer-avatar ks-transfer-avatar-letters", HtmlNodes.Text(letters));
        }
    }
}
