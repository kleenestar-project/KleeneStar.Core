using KleeneStar.Core.WebControl;
using WebExpress.WebUI.WebEditor;

namespace KleeneStar.Core.Test.WebControl
{
    /// <summary>
    /// Tests the documents the application writes itself.
    /// </summary>
    public class UnitTestProseDocument
    {
        /// <summary>
        /// Verifies that the document is one the editor reads and that texts stay texts.
        /// </summary>
        [Fact]
        public void WritesAnEditorDocument()
        {
            var document = new ProseDocument()
                .Paragraph(ProseDocument.Image("/banner?a=1&b=2", "Banner"))
                .Heading("Rules & <roles>")
                .List(true, [[ProseDocument.Text("One", "bold"), ProseDocument.Text(" — first")]])
                .ToString();

            Assert.True(EditorState.IsState(document));
            Assert.Contains("Rules & <roles> One — first", ProseText.ToPlainText(document));

            var nodes = ProseText.ToNodes(document);
            Assert.Equal(3, nodes.Count);
            Assert.StartsWith("<ol>", nodes[2].ToString().Trim());
            Assert.Equal(["/banner?a=1&b=2"], ProseText.Images(document));
        }

        /// <summary>
        /// Verifies that a stored description is taken over: a document with its blocks, also out of
        /// rows and regions, plain text with its words.
        /// </summary>
        /// <param name="description">The stored description.</param>
        [Theory]
        [InlineData("""{"version":1,"doc":{"type":"doc","children":[{"type":"row","children":[{"type":"region","children":[{"type":"p","children":[{"type":"text","text":"R&D desk","marks":{}}]}]}]}]}}""")]
        [InlineData("R&D desk")]
        public void AppendTakesOverADescription(string description)
        {
            var document = new ProseDocument().Paragraph("Start").Append(description).ToString();

            Assert.True(EditorState.IsState(document));
            Assert.Equal("Start R&D desk", ProseText.ToPlainText(document));
            Assert.DoesNotContain("region", document);
        }
    }
}
