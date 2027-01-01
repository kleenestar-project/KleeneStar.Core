using KleeneStar.Core.WebControl;
using System;
using System.Text.Json;
using System.Text.Json.Nodes;
using WebExpress.WebUI.WebPdf;

namespace KleeneStar.Core.WebReport.Formats
{
    /// <summary>
    /// The formulas of a document nobody puts on paper, as the LaTeX they were written in: what the page
    /// shows of an add-on whose plugin is not installed or not active (<c>editor/addons/missing.js</c>).
    /// </summary>
    /// <remarks>
    /// The framework leaves out an add-on no <see cref="IPdfPlugin"/> is registered for, so the text takes
    /// its place before the document is converted. No plugin is named here; what counts are the settings
    /// <c>latex</c>, <c>tag</c> and <c>align</c>.
    /// </remarks>
    public static class WrittenFormulas
    {
        /// <summary>
        /// Writes the formulas of a document that nobody else puts on paper as their LaTeX.
        /// </summary>
        /// <param name="value">The stored description: an editor document, a workbook or text.</param>
        /// <returns>The document to convert, or the value as given when there is nothing to write.</returns>
        public static string ToLatex(string value)
        {
            // most documents hold no formula and are not parsed for it
            if (value is null || !value.Contains("\"latex\"", StringComparison.Ordinal) || !ProseText.IsDocument(value))
            {
                return value;
            }

            try
            {
                var document = JsonNode.Parse(value);

                return Replace(document?["doc"]) ? document.ToJsonString() : value;
            }
            catch (JsonException)
            {
                return value;
            }
        }

        /// <summary>
        /// Replaces the formulas below a node by text.
        /// </summary>
        /// <param name="node">The node.</param>
        /// <returns>True when there was one.</returns>
        private static bool Replace(JsonNode node)
        {
            if (node is not JsonObject || node["children"] is not JsonArray children)
            {
                return false;
            }

            var replaced = false;

            for (var i = 0; i < children.Count; i++)
            {
                if (Written(children[i]) is { } text)
                {
                    children[i] = text;
                    replaced = true;
                }
                else
                {
                    replaced |= Replace(children[i]);
                }
            }

            return replaced;
        }

        /// <summary>
        /// Returns the text that stands for a node.
        /// </summary>
        /// <param name="node">The node.</param>
        /// <returns>The LaTeX, for a block as a paragraph with the number beside it; null when the node is
        /// no formula, has a picture or a content of its own, or somebody else puts it on paper.</returns>
        private static JsonNode Written(JsonNode node)
        {
            if (node is not JsonObject
                || Text(node["type"]) != "addon"
                || node["attrs"] is not JsonObject attributes
                || Flag(attributes["container"])
                || attributes["data"] is not JsonObject data
                || Text(data["latex"]) is not { } latex
                || Text(data["image"]) is not null
                || Text(attributes["name"]) is not { } name
                || PdfPluginRegistry.Get(name) is not null)
            {
                return null;
            }

            var formula = ProseDocument.Text(latex, "code");

            return Flag(attributes["inline"]) ? formula : new JsonObject
            {
                ["type"] = "p",
                ["attrs"] = new JsonObject { ["align"] = Text(data["align"]) },
                ["children"] = Text(data["tag"]) is { } number ? new JsonArray(formula, ProseDocument.Text($" ({number})")) : new JsonArray(formula)
            };
        }

        /// <summary>
        /// Returns the text of a value.
        /// </summary>
        /// <param name="node">The value.</param>
        /// <returns>The text, or null for a blank one and for anything else.</returns>
        private static string Text(JsonNode node)
        {
            return node is JsonValue value && value.TryGetValue<string>(out var text) && !string.IsNullOrWhiteSpace(text) ? text.Trim() : null;
        }

        /// <summary>
        /// Returns whether a value is set.
        /// </summary>
        /// <param name="node">The value.</param>
        /// <returns>True for true alone.</returns>
        private static bool Flag(JsonNode node)
        {
            return node is JsonValue value && value.TryGetValue<bool>(out var flag) && flag;
        }
    }
}
