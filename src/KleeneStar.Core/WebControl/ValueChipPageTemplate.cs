using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebControl
{
    /// <summary>
    /// The template of a column of a table drawn by a page whose cells carry one of a few known
    /// values, each a chip with its text, its color and its icon. The counterpart for a table that
    /// loads its rows is <see cref="WebRestApi.ValueChipTemplate"/>.
    /// </summary>
    public sealed class ValueChipPageTemplate : IControlTableTemplate
    {
        private readonly IReadOnlyList<(string Id, string Text, string Color, IIcon Icon)> _values;

        /// <summary>
        /// Returns or sets the id of the template.
        /// </summary>
        public string Id { get; set; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="values">
        /// The values: what the cell carries, the text or its i18n key, the color and the icon.
        /// </param>
        public ValueChipPageTemplate(params (string Id, string Text, string Color, IIcon Icon)[] values)
        {
            _values = values;
        }

        /// <summary>
        /// Converts the template to HTML.
        /// </summary>
        /// <param name="renderContext">The context in which the template is rendered.</param>
        /// <param name="visualTree">The visual tree of the page.</param>
        /// <returns>The node of the template.</returns>
        public IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            return new HtmlElement("template")
            {
                Id = Id
            }
                .AddUserAttribute("data-type", "chip")
                .AddUserAttribute("data-color", "secondary")
                .AddUserAttribute("data-items", JsonSerializer.Serialize(_values.Select(x => new
                {
                    id = x.Id,
                    label = I18N.Translate(renderContext, x.Text),
                    color = x.Color,
                    icon = ChoiceIcon.ClassOf(x.Icon)
                })));
        }
    }
}
