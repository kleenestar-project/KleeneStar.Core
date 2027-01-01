using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using WebExpress.WebUI.WebEditor;

namespace KleeneStar.Core.WebControl
{
    /// <summary>
    /// Writes a text of the application as the document the prose editor stores, for example the
    /// home page of a new workspace.
    /// </summary>
    public sealed class ProseDocument
    {
        private static readonly JsonSerializerOptions Options = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

        private readonly JsonArray _blocks = [];

        /// <summary>
        /// Returns a run of text.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="marks">The marks of the text, for example <c>bold</c> or <c>italic</c>.</param>
        /// <returns>The node.</returns>
        public static JsonNode Text(string text, params string[] marks)
        {
            return new JsonObject
            {
                ["type"] = "text",
                ["text"] = text ?? string.Empty,
                ["marks"] = new JsonObject(marks.Select(x => KeyValuePair.Create<string, JsonNode>(x, true)))
            };
        }

        /// <summary>
        /// Returns an image.
        /// </summary>
        /// <param name="src">The address, http(s) or relative.</param>
        /// <param name="alt">The alternative text.</param>
        /// <param name="width">The width in pixels, or null for the width of the picture.</param>
        /// <returns>The node.</returns>
        public static JsonNode Image(string src, string alt, int? width = null)
        {
            var attributes = new JsonObject { ["src"] = src, ["alt"] = alt ?? string.Empty, ["align"] = "inline" };

            if (width is not null)
            {
                attributes["width"] = width.Value.ToString(CultureInfo.InvariantCulture);
            }

            return new JsonObject { ["type"] = "image", ["attrs"] = attributes };
        }

        /// <summary>
        /// Returns a run of text that links to an address.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="href">The address, http(s) or relative.</param>
        /// <returns>The node.</returns>
        public static JsonNode Link(string text, string href)
        {
            return new JsonObject
            {
                ["type"] = "text",
                ["text"] = text ?? string.Empty,
                ["marks"] = new JsonObject { ["link"] = new JsonObject { ["href"] = href } }
            };
        }

        /// <summary>
        /// Adds a paragraph.
        /// </summary>
        /// <param name="content">The texts and images of the paragraph.</param>
        /// <returns>The document.</returns>
        public ProseDocument Paragraph(params IEnumerable<JsonNode> content)
        {
            _blocks.Add(Node("p", content));

            return this;
        }

        /// <summary>
        /// Adds a paragraph of plain text.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <returns>The document.</returns>
        public ProseDocument Paragraph(string text)
        {
            return Paragraph(Text(text));
        }

        /// <summary>
        /// Adds a heading of the second level.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <returns>The document.</returns>
        public ProseDocument Heading(string text)
        {
            _blocks.Add(Node("h2", [Text(text)]));

            return this;
        }

        /// <summary>
        /// Adds a quotation of one paragraph.
        /// </summary>
        /// <param name="content">The texts of the quotation.</param>
        /// <returns>The document.</returns>
        public ProseDocument Quote(params IEnumerable<JsonNode> content)
        {
            _blocks.Add(Node("blockquote", [Node("p", content)]));

            return this;
        }

        /// <summary>
        /// Adds a list.
        /// </summary>
        /// <param name="numbered">Whether the entries are numbered.</param>
        /// <param name="entries">The entries, each the texts of a paragraph.</param>
        /// <returns>The document.</returns>
        public ProseDocument List(bool numbered, IEnumerable<IEnumerable<JsonNode>> entries)
        {
            _blocks.Add(Node(numbered ? "ol" : "ul", entries.Select(x => Node("li", [Node("p", x)]))));

            return this;
        }

        /// <summary>
        /// Adds a stored description. A document adds its blocks; anything else - a sentence or
        /// a workbook - adds a paragraph with its words.
        /// </summary>
        /// <param name="description">The stored description.</param>
        /// <returns>The document.</returns>
        public ProseDocument Append(string description)
        {
            if (ProseText.IsDocument(description))
            {
                foreach (var block in Blocks(JsonNode.Parse(description)["doc"]["children"] as JsonArray).ToList())
                {
                    _blocks.Add(block.DeepClone());
                }

                return this;
            }

            var text = ProseText.ToPlainText(description) ?? string.Empty;

            return Paragraph(string.Join(' ', text.Split((char[])null, System.StringSplitOptions.RemoveEmptyEntries)));
        }

        /// <summary>
        /// Returns the document as it is stored.
        /// </summary>
        /// <returns>The serialized editor document.</returns>
        public override string ToString()
        {
            return new JsonObject
            {
                ["version"] = 1,
                ["doc"] = new JsonObject { ["type"] = "doc", ["children"] = _blocks.DeepClone() }
            }.ToJsonString(Options);
        }

        /// <summary>
        /// Returns the blocks of a document without the rows and regions they are laid out in.
        /// </summary>
        /// <param name="nodes">The nodes.</param>
        /// <returns>The blocks.</returns>
        private static IEnumerable<JsonNode> Blocks(JsonArray nodes)
        {
            return (nodes ?? []).Where(x => x is not null).SelectMany(x => x["type"]?.ToString() is "row" or "region"
                ? Blocks(x["children"] as JsonArray)
                : [x]);
        }

        /// <summary>
        /// Returns a node with children.
        /// </summary>
        /// <param name="type">The type of the node.</param>
        /// <param name="children">The children.</param>
        /// <returns>The node.</returns>
        private static JsonObject Node(string type, IEnumerable<JsonNode> children)
        {
            return new JsonObject
            {
                ["type"] = type,
                ["attrs"] = new JsonObject(),
                ["children"] = new JsonArray([.. children])
            };
        }
    }
}
