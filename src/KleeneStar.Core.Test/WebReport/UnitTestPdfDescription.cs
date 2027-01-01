using KleeneStar.Core.WebReport;
using KleeneStar.Core.WebReport.Formats;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebUI.WebPdf;
using WebExpress.WebUI.WebPdf.Element;

namespace KleeneStar.Core.Test.WebReport
{
    /// <summary>
    /// Tests what the PDF export of an object (<see cref="PdfObjectExportFormat"/>) makes of a description
    /// written in the editor: its structure, and the pages its print add-ons <c>ks-pagebreak</c> and
    /// <c>ks-orientation</c> begin and turn. The file itself is read, not only the model behind it.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestPdfDescription : IDisposable
    {
        private readonly List<string> _registered = [];

        /// <summary>
        /// Registers the print add-ons under the names their attributes carry, as a host does.
        /// </summary>
        public UnitTestPdfDescription()
        {
            foreach (var plugin in new IPdfPlugin[] { new PageBreakPdfAddon(), new OrientationPdfAddon() })
            {
                var name = plugin.GetType().CustomAttributes.Single(x => x.AttributeType == typeof(NameAttribute))
                    .ConstructorArguments[0].Value.ToString();

                Assert.True(PdfPluginRegistry.Register(name, plugin));
                _registered.Add(name);
            }
        }

        /// <summary>
        /// Removes the add-ons.
        /// </summary>
        public void Dispose()
        {
            _registered.ForEach(x => PdfPluginRegistry.Remove(x));
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Tests that headings, paragraphs, lists and tables stay what they are, in the document and
        /// in the file: headings are larger and in the bookmarks, items carry their markers and
        /// cells stand beside each other.
        /// </summary>
        [Fact]
        public void KeepsStructure()
        {
            var description = Document
            (
                Node("h2", Text("Causes")),
                Node("p", Text("The "), """{"type":"text","text":"fuser","marks":{"bold":true}}""", Text(" is worn.")),
                Node("ul", Node("li", Node("p", Text("Heat"))), Node("li", Node("p", Text("Dust")), Node("ul", Node("li", Node("p", Text("Paper dust")))))),
                Node("ol", Node("li", Node("p", Text("Open"))), Node("li", Node("p", Text("Clean")))),
                Node("table", Node("tbody", Node("tr", Node("th", Node("p", Text("Part"))), Node("th", Node("p", Text("Price")))), Node("tr", Node("td", Node("p", Text("Fuser"))), Node("td", Node("p", Text("120"))))))
            );
            var document = PdfObjectExportFormat.ToPdf(Record(description));
            var blocks = Description(document);

            Assert.Equal("Causes", Assert.IsType<PdfBlockElementHeading>(blocks[0]).PlainText);
            Assert.Equal("The fuser is worn.", Assert.IsType<PdfBlockElementParagraph>(blocks[1]).PlainText);
            Assert.IsType<PdfBlockElementList>(blocks[2]);
            Assert.IsType<PdfBlockElementList>(blocks[3]);

            var table = Assert.IsType<PdfBlockElementTable>(blocks[4]);
            Assert.Equal([true, false], table.Rows.Select(x => x.Header));
            Assert.All(table.Rows, x => Assert.Equal(2, x.Cells.Count()));
            Assert.Equal(5, blocks.Count);

            var file = new File(document);
            var runs = file.Runs(0);

            (string Text, string Font, float Size, float X, float Y) Run(string text) => runs.Single(x => x.Text == text);

            Assert.True(Run("Causes").Size > Run("Heat").Size);
            Assert.Contains("/Title (Causes)", file.Raw);
            Assert.NotEqual(Run("fuser").Font, Run("Heat").Font);
            Assert.True(Run("Paper dust").X > Run("Dust").X);
            Assert.Contains(runs, x => x.Text == "1." && x.Y == Run("Open").Y && x.X < Run("Open").X);
            Assert.Contains(runs, x => x.Text == "2." && x.Y == Run("Clean").Y);
            Assert.Equal(Run("Part").Y, Run("Price").Y);
            Assert.Equal(Run("Price").X, Run("120").X);
            Assert.True(Run("120").X > Run("Fuser").X && Run("Fuser").Y < Run("Part").Y);
        }

        /// <summary>
        /// Tests that a page break begins a page, once, and leaves no empty one behind.
        /// </summary>
        [Fact]
        public void PageBreak()
        {
            var file = new File(PdfObjectExportFormat.ToPdf(Record(Document
            (
                Node("p", Text("before")), AddOn("ks-pagebreak"), AddOn("ks-pagebreak"), Node("p", Text("after"))
            ))));

            Assert.Equal(["p", "p"], file.Pages);
            Assert.Equal(0, file.PageOf("before"));
            Assert.Equal(1, file.PageOf("after"));
        }

        /// <summary>
        /// Tests that the orientation turns the pages of its content alone, whatever its case, and
        /// that landscape is what an add-on without the property means.
        /// </summary>
        /// <param name="data">The properties of the add-on.</param>
        /// <param name="pages">The pages: portrait or landscape.</param>
        [Theory]
        [InlineData("{}", "p,l,p")]
        [InlineData("{\"orientation\":\"landscape\"}", "p,l,p")]
        [InlineData("{\"orientation\":\"sideways\"}", "p,l,p")]
        [InlineData("{\"orientation\":\"Portrait\"}", "p")]
        public void Orientation(string data, string pages)
        {
            var file = new File(PdfObjectExportFormat.ToPdf(Record(Document
            (
                Node("p", Text("before")), AddOn("ks-orientation", data, Node("h2", Text("Wide")), Node("p", Text("turned"))), Node("p", Text("after"))
            ))));

            Assert.Equal(pages, string.Join(",", file.Pages));

            if (file.Pages.Count > 1)
            {
                Assert.Equal([0, 1, 1, 2], new[] { "before", "Wide", "turned", "after" }.Select(file.PageOf));
            }
        }

        /// <summary>
        /// Tests that the sections after a description that ends turned stand upright again, and
        /// that a break within an orientation keeps it.
        /// </summary>
        [Fact]
        public void OrientationWithPageBreak()
        {
            var file = new File(PdfObjectExportFormat.ToPdf(Record(Document
            (
                AddOn("ks-orientation", "{}", Node("p", Text("one")), AddOn("ks-pagebreak"), Node("p", Text("two")))
            ))));

            Assert.Equal(["p", "l", "l", "p"], file.Pages);
            Assert.Equal([1, 2], new[] { "one", "two" }.Select(file.PageOf));
            Assert.Contains(file.Runs(3), x => x.Text.Length > 0);
        }

        /// <summary>
        /// Returns the blocks of the description: what stands between its heading and the next section.
        /// </summary>
        /// <param name="document">The document.</param>
        /// <returns>The blocks.</returns>
        private static List<PdfBlockElement> Description(PdfDocument document)
        {
            // title, attributes, heading of the description; two sections of two blocks follow it
            return [.. document.Elements.Skip(3).SkipLast(4)];
        }

        /// <summary>
        /// Builds a record of a description alone.
        /// </summary>
        /// <param name="description">The stored description.</param>
        /// <returns>The record.</returns>
        private static ObjectExportRecord Record(string description)
        {
            return new ObjectExportRecord
            {
                Key = "SD-12",
                Summary = "Printer offline",
                Attributes = [new ObjectExportAttribute("key", "Key", "SD-12", "SD-12")],
                Description = description,
                Fields = [],
                Relations = [],
                Comments = [],
                Culture = CultureInfo.GetCultureInfo("en-US"),
                Exported = new DateTime(2026, 11, 13, 9, 0, 0, DateTimeKind.Utc)
            };
        }

        /// <summary>
        /// Builds an editor document of nodes.
        /// </summary>
        private static string Document(params string[] nodes)
        {
            return $"{{\"version\":1,\"doc\":{Node("doc", nodes)}}}";
        }

        /// <summary>
        /// Builds a node with children.
        /// </summary>
        private static string Node(string type, params string[] children)
        {
            return $"{{\"type\":\"{type}\",\"children\":[{string.Join(",", children)}]}}";
        }

        /// <summary>
        /// Builds a text node.
        /// </summary>
        private static string Text(string text)
        {
            return $"{{\"type\":\"text\",\"text\":\"{text}\"}}";
        }

        /// <summary>
        /// Builds an add-on.
        /// </summary>
        private static string AddOn(string name, string data = "{}", params string[] children)
        {
            var container = children.Length > 0 ? "true" : "false";

            return $"{{\"type\":\"addon\",\"attrs\":{{\"name\":\"{name}\",\"inline\":false,\"container\":{container},\"data\":{data}}},\"children\":[{string.Join(",", children)}]}}";
        }

        /// <summary>
        /// Reads an uncompressed PDF file: its pages with their format and their text runs.
        /// </summary>
        private sealed class File
        {
            private readonly List<string> _contents;

            /// <summary>
            /// Gets the file as text.
            /// </summary>
            public string Raw { get; }

            /// <summary>
            /// Gets the format of the pages: <c>p</c> for A4 portrait, <c>l</c> for A4 landscape.
            /// </summary>
            public IReadOnlyList<string> Pages { get; }

            /// <summary>
            /// Writes and reads a document.
            /// </summary>
            /// <param name="document">The document.</param>
            public File(PdfDocument document)
            {
                document.Compress = false;
                Raw = Encoding.Latin1.GetString(document.ToArray());

                var pages = Regex.Matches(Raw, @"/Type /Page /Parent .*? /MediaBox \[0 0 ([\d.]+) ([\d.]+)\].*? /Contents (\d+) 0 R").ToList();

                Pages = [.. pages.Select(x => (x.Groups[1].Value, x.Groups[2].Value) switch
                {
                    ("595.28", "841.89") => "p",
                    ("841.89", "595.28") => "l",
                    var size => size.ToString()
                })];
                _contents = [.. pages.Select(x => Regex.Match(Raw, $@"\n{x.Groups[3].Value} 0 obj\n.*?stream\n(.*?)\nendstream", RegexOptions.Singleline).Groups[1].Value)];

                Assert.Contains($"/Count {Pages.Count} ", Raw);
            }

            /// <summary>
            /// Returns the text runs of a page.
            /// </summary>
            /// <param name="page">The index of the page.</param>
            /// <returns>The runs in drawing order.</returns>
            public List<(string Text, string Font, float Size, float X, float Y)> Runs(int page)
            {
                float Number(string value) => float.Parse(value, CultureInfo.InvariantCulture);

                return [.. Regex.Matches(_contents[page], @"BT /(F\d+) ([\d.]+) Tf .*? rg ([\d.-]+) ([\d.-]+) Td \((.*?)\) Tj ET")
                    .Select(x => (x.Groups[5].Value.Trim(), x.Groups[1].Value, Number(x.Groups[2].Value), Number(x.Groups[3].Value), Number(x.Groups[4].Value)))];
            }

            /// <summary>
            /// Returns the page a text stands on.
            /// </summary>
            /// <param name="text">The text.</param>
            /// <returns>The index of the page.</returns>
            public int PageOf(string text)
            {
                return Enumerable.Range(0, Pages.Count).Single(x => Runs(x).Any(r => r.Text == text));
            }
        }
    }
}
