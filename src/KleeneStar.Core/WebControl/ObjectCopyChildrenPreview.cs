using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebPage;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebControl
{
    /// <summary>
    /// The preview of the sub-objects step of the copy wizard: the sub-objects the copy takes
    /// along as a tree, each with the name its copy will carry.
    /// </summary>
    /// <remarks>
    /// The server writes the original names (<c>data-summary</c>) and the names of the inputs of
    /// the step; <c>Assets/js/kleenestar.core.object.copy.js</c>
    /// (<c>kleenestar.core.ObjectCopyPreviewCtrl</c>) applies the rename as it is typed, like
    /// <see cref="WebManager.ObjectRename.Apply"/> does on the server, and dims the list while
    /// the switch is off. At most <see cref="ObjectCopyChildren.PreviewLimit"/> rows are listed,
    /// the rest is counted.
    /// </remarks>
    public sealed class ObjectCopyChildrenPreview : ControlFormItem, IControlFormLabel
    {
        /// <summary>
        /// Gets or sets the label of the preview.
        /// </summary>
        public Func<IRenderControlContext, string> Label { get; set; }

        /// <summary>
        /// Gets or sets the sub-objects in tree order with their depth below the original.
        /// </summary>
        public IReadOnlyList<(ObjectEntity Object, int Depth)> Children { get; set; } = [];

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The id of the control.</param>
        public ObjectCopyChildrenPreview(string id = null)
            : base(id)
        {
        }

        /// <summary>
        /// Initializes the form item; the preview holds no value.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        public override void Initialize(IRenderControlFormContext renderContext)
        {
        }

        /// <summary>
        /// Converts the control to an HTML representation.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <returns>An HTML node representing the rendered control.</returns>
        public override IHtmlNode Render(IRenderControlFormContext renderContext, IVisualTreeControl visualTree)
        {
            var children = Children ?? [];
            var html = new HtmlElementTextContentDiv()
            {
                Id = Id,
                Class = Css.Concatenate("wx-kleenestar-copy-preview", "ks-copy-preview", GetClasses(renderContext)),
                Style = GetStyles(renderContext)
            }
                .AddUserAttribute("data-field-copy", ObjectCopyChildren.CopyField)
                .AddUserAttribute("data-field-find", ObjectCopyChildren.FindField)
                .AddUserAttribute("data-field-replace", ObjectCopyChildren.ReplaceField)
                .AddUserAttribute("data-field-prefix", ObjectCopyChildren.PrefixField)
                .AddUserAttribute("data-field-suffix", ObjectCopyChildren.SuffixField);

            // the form groups label inputs only, so the preview carries its label itself, in the
            // look of theirs
            var label = Label?.Invoke(renderContext);

            if (!string.IsNullOrWhiteSpace(label))
            {
                var text = I18N.Translate(renderContext.Request?.Culture, label);

                html.Add(new HtmlElementTextSemanticsSpan(new HtmlText(text.EndsWith(':') ? text : text + ":")) { Class = "wx-form-label d-block" });
            }

            // as high as the inputs beside it, scrolling within (kleenestar.css, .ks-copy-preview-box)
            var box = new HtmlElementTextContentDiv()
            {
                Class = "ks-copy-preview-box border rounded p-2"
            };

            var list = new HtmlElementTextContentUl() { Class = "list-unstyled mb-0" };

            foreach (var (child, depth) in children.Take(ObjectCopyChildren.PreviewLimit))
            {
                var summary = child.Summary ?? string.Empty;

                list.Add(new HtmlElementTextContentLi()
                {
                    Class = "ks-copy-preview-row text-truncate",
                    Style = $"padding-left: {((depth - 1) * 1.25).ToString(CultureInfo.InvariantCulture)}rem"
                }
                    .AddUserAttribute("data-summary", summary)
                    .Add(new HtmlElementTextSemanticsSpan(new HtmlText(child.Key)) { Class = "text-secondary small me-2" })
                    .Add(new HtmlElementTextSemanticsSpan(new HtmlText(summary)) { Class = "ks-copy-preview-name" }));
            }

            box.Add(list);
            html.Add(box);

            if (children.Count > ObjectCopyChildren.PreviewLimit)
            {
                box.Add(new HtmlElementTextContentP()
                {
                    Class = "text-secondary small mb-0 mt-1",
                    Text = string.Format
                    (
                        renderContext.Request?.Culture ?? CultureInfo.InvariantCulture,
                        I18N.Translate(renderContext.Request?.Culture, "kleenestar.core:object.copy.children.more"),
                        children.Count - ObjectCopyChildren.PreviewLimit
                    )
                });
            }

            return html;
        }
    }
}
