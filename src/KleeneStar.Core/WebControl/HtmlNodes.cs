using System.Collections.Generic;
using System.Linq;
using WebExpress.WebCore.WebHtml;

namespace KleeneStar.Core.WebControl
{
    /// <summary>
    /// Shortens the building of element trees. Markup is composed of elements, never of
    /// strings: an element encodes its texts and attribute values itself.
    /// </summary>
    internal static class HtmlNodes
    {
        /// <summary>
        /// Returns a text.
        /// </summary>
        /// <param name="value">The text, encoded when it is written.</param>
        /// <returns>The node.</returns>
        public static IHtmlNode Text(string value)
        {
            return new HtmlText(value ?? string.Empty);
        }

        /// <summary>
        /// Returns a <c>div</c>.
        /// </summary>
        /// <param name="css">The classes.</param>
        /// <param name="nodes">The content, null entries left out.</param>
        /// <returns>The element.</returns>
        public static HtmlElement Div(string css, params IEnumerable<IHtmlNode> nodes)
        {
            return new HtmlElementTextContentDiv(Present(nodes)) { Class = css };
        }

        /// <summary>
        /// Returns a <c>span</c>.
        /// </summary>
        /// <param name="css">The classes, or null.</param>
        /// <param name="nodes">The content, null entries left out.</param>
        /// <returns>The element.</returns>
        public static HtmlElement Span(string css, params IEnumerable<IHtmlNode> nodes)
        {
            return new HtmlElementTextSemanticsSpan(Present(nodes)) { Class = css };
        }

        /// <summary>
        /// Returns a paragraph.
        /// </summary>
        /// <param name="css">The classes, or null.</param>
        /// <param name="nodes">The content, null entries left out.</param>
        /// <returns>The element.</returns>
        public static HtmlElement Paragraph(string css, params IEnumerable<IHtmlNode> nodes)
        {
            return new HtmlElementTextContentP(Present(nodes)) { Class = css };
        }

        /// <summary>
        /// Returns a <c>label</c>.
        /// </summary>
        /// <param name="css">The classes.</param>
        /// <param name="nodes">The content, null entries left out.</param>
        /// <returns>The element.</returns>
        public static HtmlElement Label(string css, params IEnumerable<IHtmlNode> nodes)
        {
            return new HtmlElementFieldLabel(Present(nodes)) { Class = css };
        }

        /// <summary>
        /// Returns a button that submits nothing.
        /// </summary>
        /// <param name="css">The classes.</param>
        /// <param name="nodes">The content, null entries left out.</param>
        /// <returns>The element.</returns>
        public static HtmlElement Button(string css, params IEnumerable<IHtmlNode> nodes)
        {
            return new HtmlElementFieldButton(Present(nodes)) { Class = css, Type = "button" };
        }

        /// <summary>
        /// Returns a link.
        /// </summary>
        /// <param name="css">The classes, or null.</param>
        /// <param name="href">The address, or null.</param>
        /// <param name="nodes">The content, null entries left out.</param>
        /// <returns>The element.</returns>
        public static HtmlElement Link(string css, string href, params IEnumerable<IHtmlNode> nodes)
        {
            return new HtmlElementTextSemanticsA(Present(nodes)) { Class = css, Href = href };
        }

        /// <summary>
        /// Returns an input.
        /// </summary>
        /// <param name="css">The classes.</param>
        /// <param name="type">The type of the input.</param>
        /// <returns>The element.</returns>
        public static HtmlElement Input(string css, string type)
        {
            return new HtmlElementFieldInput() { Class = css, Type = type };
        }

        /// <summary>
        /// Returns an icon of the light set that decorates the text beside it.
        /// </summary>
        /// <param name="name">The name of the icon, for example <c>circle-check</c>.</param>
        /// <param name="css">Further classes, or null.</param>
        /// <returns>The element.</returns>
        public static HtmlElement Icon(string name, string css = null)
        {
            return new HtmlElementTextSemanticsI() { Class = Css.Concatenate("wx-icon-light", "wx-icon-light-" + name, css) }
                .With("aria-hidden", "true");
        }

        /// <summary>
        /// Sets an attribute.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <param name="name">The name of the attribute.</param>
        /// <param name="value">The value, encoded when it is written.</param>
        /// <returns>The element.</returns>
        public static HtmlElement With(this HtmlElement element, string name, string value)
        {
            element.AddUserAttribute(name, value ?? string.Empty);

            return element;
        }

        /// <summary>
        /// Sets an attribute without a value, for example <c>hidden</c>.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <param name="name">The name of the attribute.</param>
        /// <returns>The element.</returns>
        public static HtmlElement With(this HtmlElement element, string name)
        {
            element.AddUserAttribute(name);

            return element;
        }

        /// <summary>
        /// Leaves the missing nodes out.
        /// </summary>
        /// <param name="nodes">The nodes, some null.</param>
        /// <returns>The nodes that are there.</returns>
        private static IHtmlNode[] Present(IEnumerable<IHtmlNode> nodes)
        {
            return [.. nodes.Where(x => x is not null)];
        }
    }
}
