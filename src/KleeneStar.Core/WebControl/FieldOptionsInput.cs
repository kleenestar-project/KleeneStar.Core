using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebControl
{
    /// <summary>
    /// Edits an ordered list of selectable field options.
    /// </summary>
    internal sealed class FieldOptionsInput : ControlFormItemInputTag
    {
        /// <summary>
        /// Gets or sets whether the choices are edited in a table.
        /// </summary>
        public bool UseTable { get; set; }

        /// <summary>
        /// Gets or sets whether the option editor allows nesting.
        /// </summary>
        public bool Hierarchical { get; set; }

        /// <summary>
        /// Gets or sets the current JSON parent mapping for the hierarchy.
        /// </summary>
        public string Parents { get; set; }

        /// <summary>
        /// Renders the option editor using the tag input's list value and presentation.
        /// </summary>
        /// <param name="renderContext">The form rendering context.</param>
        /// <param name="visualTree">The visual tree containing the input.</param>
        /// <returns>The rendered options input.</returns>
        public override IHtmlNode Render(IRenderControlFormContext renderContext, IVisualTreeControl visualTree)
        {
            var input = base.Render(renderContext, visualTree);
            return !UseTable ? input : input
                .RemoveClass("wx-webui-input-tag")
                .AddClass("wx-kleenestar-field-options")
                .AddUserAttribute("data-parent-field", Hierarchical ? nameof(Model.Entities.Field.OptionParents) : null)
                .AddUserAttribute("data-option-parents", Hierarchical ? Parents : null);
        }
    }
}
