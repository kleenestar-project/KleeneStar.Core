using System;
using System.Collections.Generic;
using System.Text.Json;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebEditor;

namespace KleeneStar.Core.WebControl
{
    /// <summary>
    /// Reads a description as a line of text, and answers whether it says anything at all,
    /// whichever way it was written.
    /// </summary>
    /// <remarks>
    /// Every entity dialog edits its description with the prose editor, which stores its
    /// versioned json document rather than text - so a description written through a dialog
    /// is <c>{"version":1,"doc":…}</c>, while a seeded one is the sentence itself. A card, a
    /// table cell or a tooltip wants the words either way, and printing the document as it is
    /// stored shows the reader the serialization instead. The framework extracts text directly from the structured
    /// document through <see cref="EditorState.ToPlainText"/>. Plain application text
    /// passes through untouched. A document rendered as a spreadsheet stores a workbook in the
    /// same column; <see cref="WorkbookText"/> recognises it first and answers its cells.
    /// </remarks>
    public static class ProseText
    {
        /// <summary>
        /// Decides whether a value is an editor document.
        /// </summary>
        /// <remarks>
        /// The framework finds out by parsing, which throws (and catches) for every plain
        /// text; a document is a json object, so only a value opening with a brace is worth
        /// reading.
        /// </remarks>
        /// <param name="value">The stored value, or null.</param>
        /// <returns>True when the value is a document of the editor.</returns>
        public static bool IsDocument(string value)
        {
            return value.AsSpan().TrimStart().StartsWith("{") && EditorState.IsState(value);
        }

        /// <summary>
        /// Returns the plain text of a description.
        /// </summary>
        /// <param name="value">The stored description: an editor document or text.</param>
        /// <returns>
        /// The words of the document with blocks separated by a single space and an object it
        /// references as its key (<see cref="ObjectReferences"/>), the text itself
        /// when it is no document, or the value as given when it is blank or does not parse.
        /// </returns>
        public static string ToPlainText(string value)
        {
            // workbook previews use the application text limit
            if (WorkbookText.Read(value) is { } workbook)
            {
                return WorkbookText.ToPlainText(workbook);
            }

            if (string.IsNullOrWhiteSpace(value) || !IsDocument(value))
            {
                return value;
            }

            try
            {
                return EditorState.ToPlainText(ObjectReferences.ToKeys(value));
            }
            catch (JsonException)
            {
                // a string that starts with a brace and is no document is shown as it is
                return value;
            }
        }

        /// <summary>
        /// Returns a description as the document the editor and its reading view take.
        /// </summary>
        /// <remarks>
        /// Both read a value that is no document as markup of a former editor. A plain text is
        /// therefore handed over as a document of its lines, so a tag somebody typed is shown as
        /// the text it is.
        /// </remarks>
        /// <param name="value">The stored description: an editor document or text.</param>
        /// <returns>The document, or the value as given when it is blank or a workbook.</returns>
        public static string ToDocument(string value)
        {
            return string.IsNullOrWhiteSpace(value) || WorkbookText.IsWorkbook(value) || IsDocument(value)
                ? value
                : EditorState.FromText(value);
        }

        /// <summary>
        /// Returns the value a text is stored as: plain text stays readable as it is, one with a
        /// character markup is written with becomes a document, so no reader can take it for
        /// markup.
        /// </summary>
        /// <param name="value">The text to store: an editor document, a workbook or text.</param>
        /// <returns>The value to store.</returns>
        public static string ForStorage(string value)
        {
            return value is not null && value.AsSpan().IndexOfAny('<', '&') >= 0 ? ToDocument(value) : value;
        }

        /// <summary>
        /// Returns a description as elements, for a page composed on the server.
        /// </summary>
        /// <param name="value">The stored description: an editor document or text.</param>
        /// <returns>The elements; none for a blank value.</returns>
        public static IReadOnlyList<IHtmlNode> ToNodes(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return [];
            }

            if (WorkbookText.Read(value) is { } workbook)
            {
                return [new HtmlText(WorkbookText.ToPlainText(workbook))];
            }

            try
            {
                return EditorState.ToNodes(ObjectReferences.ToLinks(ToDocument(value)));
            }
            catch (JsonException)
            {
                // a document that does not parse is shown as the text it is
                return [new HtmlText(value)];
            }
        }

        /// <summary>
        /// Returns the addresses of the pictures a description shows.
        /// </summary>
        /// <param name="value">The stored description.</param>
        /// <returns>The addresses in document order; none for anything but a document.</returns>
        public static IReadOnlyList<string> Images(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || WorkbookText.IsWorkbook(value) || !IsDocument(value))
            {
                return [];
            }

            try
            {
                return EditorState.Images(value);
            }
            catch (JsonException)
            {
                return [];
            }
        }

        /// <summary>
        /// Decides whether a description says nothing.
        /// </summary>
        /// <remarks>
        /// A prose editor never submits an empty string: a surface nobody wrote into is still a
        /// document, <c>{"version":1,"doc":{…}}</c> around one empty paragraph, and a caller
        /// comparing it against the empty string reads it as something the user said. The
        /// document is measured with the framework's own reader
        /// (<see cref="EditorState.ValidationText"/>), which counts a picture, an atom and a
        /// rule as one position each - a post that is a photograph and no sentence carries
        /// something, and only a document with neither words nor content is empty.
        /// </remarks>
        /// <param name="value">The stored description: an editor document or text.</param>
        /// <returns>
        /// True when the value is null, blank, or a document nobody put anything into.
        /// </returns>
        public static bool IsEmpty(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return true;
            }

            // a workbook is empty when no cell carries anything
            if (WorkbookText.Read(value) is { } workbook)
            {
                return workbook.IsEmpty;
            }

            if (!IsDocument(value))
            {
                return false;
            }

            try
            {
                return EditorState.IsEmpty(value);
            }
            catch (JsonException)
            {
                // a string that starts with a brace and is no document says whatever it says
                return false;
            }
        }

    }
}
