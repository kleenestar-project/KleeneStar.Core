using System;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace KleeneStar.Core.WebControl
{
    /// <summary>
    /// The references to objects within a stored document, the editor add-on <c>ks-object</c>.
    /// </summary>
    /// <remarks>
    /// The document stores the key alone; the title and the state are drawn by a script of the
    /// core's pages. Where that script is missing - in the portal, on paper, in a line of text - the
    /// reference would be drawn as nothing and the sentence around it would lose its object. There
    /// the key takes its place. It is what the author wrote; the title is never told, because the
    /// reader may not be allowed to know it.
    /// </remarks>
    public static class ObjectReferences
    {
        /// <summary>
        /// The name of the add-on.
        /// </summary>
        public const string AddonName = "ks-object";

        /// <summary>
        /// Writes the references of a document as the keys they name.
        /// </summary>
        /// <param name="value">The stored description: an editor document, a workbook or text.</param>
        /// <returns>The document, or the value as given when it holds no reference.</returns>
        public static string ToKeys(string value)
        {
            return Replace(value, _ => null);
        }

        /// <summary>
        /// Writes the references of a document as the keys they name, linked to the page of the
        /// object where the reader may open it.
        /// </summary>
        /// <param name="value">The stored description: an editor document, a workbook or text.</param>
        /// <param name="link">Returns the address of the object with a key, or null for none; by
        /// default the detail page of an object the reader may read.</param>
        /// <returns>The document, or the value as given when it holds no reference.</returns>
        public static string ToLinks(string value, Func<string, string> link = null)
        {
            return Replace(value, link ?? Address);
        }

        /// <summary>
        /// Returns the address of the detail page of an object.
        /// </summary>
        /// <param name="key">The key.</param>
        /// <returns>The address, or null when the reader finds no such object.</returns>
        private static string Address(string key)
        {
            return CoreHub.ObjectManager.GetObjectByKey(key) is { } @object
                ? CoreHub.ObjectKindManager.ResolveDetailUri(@object)?.ToString()
                : null;
        }

        /// <summary>
        /// Replaces the references of a document by text.
        /// </summary>
        /// <param name="value">The stored value.</param>
        /// <param name="link">Returns the address of the object with a key, or null for none.</param>
        /// <returns>The document, or the value as given when there is nothing to replace.</returns>
        private static string Replace(string value, Func<string, string> link)
        {
            // most documents hold no reference and are not parsed for it
            if (value is null || !value.Contains(AddonName, StringComparison.Ordinal) || !ProseText.IsDocument(value))
            {
                return value;
            }

            try
            {
                var document = JsonNode.Parse(value);

                Replace(document?["doc"], link);

                return document?.ToJsonString() ?? value;
            }
            catch (JsonException)
            {
                return value;
            }
        }

        /// <summary>
        /// Replaces the references below a node by text.
        /// </summary>
        /// <param name="node">The node.</param>
        /// <param name="link">Returns the address of the object with a key, or null for none.</param>
        private static void Replace(JsonNode node, Func<string, string> link)
        {
            if (node is not JsonObject || node["children"] is not JsonArray children)
            {
                return;
            }

            for (var i = 0; i < children.Count; i++)
            {
                if (KeyOf(children[i]) is { } key)
                {
                    children[i] = link(key) is { Length: > 0 } address ? ProseDocument.Link(key, address) : ProseDocument.Text(key);
                }
                else
                {
                    Replace(children[i], link);
                }
            }
        }

        /// <summary>
        /// Returns the key a node references.
        /// </summary>
        /// <param name="node">The node.</param>
        /// <returns>The key, or null when the node is no reference or names no object.</returns>
        private static string KeyOf(JsonNode node)
        {
            return node is JsonObject
                && node["attrs"] is JsonObject attributes
                && Text(attributes["name"]) == AddonName
                && attributes["data"] is JsonObject data
                && Text(data["key"]) is { } key
                && !string.IsNullOrWhiteSpace(key)
                    ? key.Trim()
                    : null;
        }

        /// <summary>
        /// Returns the text of a value.
        /// </summary>
        /// <param name="node">The value.</param>
        /// <returns>The text, or null for anything else.</returns>
        private static string Text(JsonNode node)
        {
            return node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
        }
    }
}
