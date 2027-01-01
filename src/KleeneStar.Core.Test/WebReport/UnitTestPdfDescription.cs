using KleeneStar.Core.WebReport;
using KleeneStar.Core.WebReport.Formats;
using KleeneStar.Model.Entities;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO.Compression;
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
    /// <c>ks-orientation</c> begin and turn, and the picture or the formula of an add-on whose plugin is missing. The file
    /// itself is read, not only the model behind it.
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
            foreach (var plugin in new IPdfPlugin[] { new PageBreakPdfAddon(), new OrientationPdfAddon(), new PicturePdfAddon() })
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
        /// Tests that an add-on whose plugin is missing is its picture, in the size and at the side the page
        /// shows it, that a picture the reader may not see, a deleted one and a foreign one are left out,
        /// and that an add-on somebody else puts on paper is left to them.
        /// </summary>
        [Fact]
        public void PictureOfMissingAddOn()
        {
            const string Database = nameof(PictureOfMissingAddOn);

            CoreHubFixture.Initialize(Database);

            var (workspaceId, classId, levelId, pageId, secretId) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

            using (var db = CoreHubFixture.CreateDbContext(Database))
            {
                db.Workspaces.Add(new Workspace { Id = workspaceId, Key = "DOC", Name = "Docs" });
                db.Classes.Add(new Class { Id = classId, Name = "Page", WorkspaceId = workspaceId });
                db.SecurityLevels.Add(new SecurityLevel { Id = levelId, Name = "Closed", ClassId = classId });
                db.Objects.Add(new Model.Entities.Object { Id = pageId, Key = "DOC-1", Summary = "Page", WorkspaceId = workspaceId, ClassId = classId });
                db.Objects.Add(new Model.Entities.Object { Id = secretId, Key = "DOC-2", Summary = "Secret", WorkspaceId = workspaceId, ClassId = classId, SecurityLevelId = levelId });
                db.SaveChanges();
            }

            string Picture(Guid id, string width = "", string align = "left", string name = "x-gone", string host = "")
            {
                return AddOn(name, $"{{\"image\":\"{host}/kleenestar/attachments/preview?id={id}\",\"alt\":\"How it works\",\"width\":\"{width}\",\"align\":\"{align}\"}}");
            }

            Attachment open;
            Attachment secret;

            using (CoreHub.SecurityLevelManager.BeginUnrestricted())
            {
                open = CoreHub.AttachmentManager.Add(pageId, "a.png", "image/png", Png(400, 200), null, null);
                secret = CoreHub.AttachmentManager.Add(secretId, "b.png", "image/png", Png(400, 200), null, null);
            }

            // 400 pixels of the file are 200 of the page, which are 150 points
            var natural = Pictures(Picture(open.Id));
            var half = Pictures(Picture(open.Id, "50", "right"));
            var noNumber = Pictures(Picture(open.Id, "NaN"));
            var nested = Pictures(Node("ul", Node("li", Node("p", Text("item")), Picture(open.Id))));

            Assert.Equal((150f, 75f), (Assert.Single(natural).Width, natural[0].Height));
            Assert.Equal((241f, 120.5f), (Assert.Single(half).Width, half[0].Height));
            Assert.True(half[0].X > natural[0].X);
            Assert.Equal(natural, noNumber);
            // the text does not flow around it on paper, the side stays
            Assert.Equal(natural, Pictures(Picture(open.Id, align: "wrap-left")));
            Assert.Equal(half, Pictures(Picture(open.Id, "50", "wrap-right")));
            Assert.Single(nested);

            Assert.Empty(Pictures(Picture(secret.Id)));
            Assert.Empty(Pictures(Picture(Guid.NewGuid())));
            Assert.Empty(Pictures(Picture(open.Id, host: "https://example.com")));
            Assert.Empty(Pictures(Picture(open.Id, host: "/")));
            Assert.Empty(Pictures(AddOn("x-gone", "{\"image\":\"\"}")));
            Assert.Empty(Pictures(Picture(open.Id, name: "ks-pagebreak")));
        }

        /// <summary>
        /// Tests that a formula whose plugin is missing is its LaTeX, at the side and with the number the
        /// page shows, and within a sentence a part of it.
        /// </summary>
        [Fact]
        public void FormulaOfMissingAddOn()
        {
            static string Formula(string align) => AddOn("x-gone", $"{{\"latex\":\" \\\\frac{{a}}{{b}} \",\"align\":\"{align}\",\"size\":\"100\",\"tag\":\"3\"}}");

            var inline = AddOn("x-gone-inline", "{\"latex\":\"x^2\"}").Replace("\"inline\":false", "\"inline\":true");
            var document = PdfObjectExportFormat.ToPdf(Record(Document
            (
                Formula("left"), Formula("center"), Formula("right"), Node("p", Text("where "), inline, Text(" grows")), Node("ul", Node("li", Formula("left")))
            )));
            var blocks = Description(document);

            Assert.Equal([@"\frac{a}{b} (3)", @"\frac{a}{b} (3)", @"\frac{a}{b} (3)", "where x^2 grows"], blocks.Take(4).Select(x => Assert.IsType<PdfBlockElementParagraph>(x).PlainText));

            var runs = new File(document).Runs(0);
            var formulas = runs.Where(x => x.Text.StartsWith(@"\\frac", StringComparison.Ordinal)).ToList();

            Assert.Equal(4, formulas.Count);
            Assert.True(formulas[0].X < formulas[1].X && formulas[1].X < formulas[2].X);
            Assert.NotEqual(runs.First(x => x.Text.StartsWith("where", StringComparison.Ordinal)).Font, formulas[0].Font);
        }

        /// <summary>
        /// Tests that a formula somebody else puts on paper is left to them, and that one without LaTeX, one
        /// with a picture and one with a content of its own are no formulas.
        /// </summary>
        [Fact]
        public void WithoutMissingFormula()
        {
            foreach (var node in new[]
            {
                AddOn("ks-pagebreak", "{\"latex\":\"x\"}"),
                AddOn("x-gone", "{\"latex\":\" \"}"),
                AddOn("x-gone", "{\"latex\":2}"),
                AddOn("x-gone", "{\"latex\":\"x\",\"image\":\"/a.png\"}"),
                AddOn("x-gone", "{\"latex\":\"x\"}", Node("p", Text("content")))
            })
            {
                var value = Document(node);

                Assert.Same(value, WrittenFormulas.ToLatex(value));
            }
        }

        /// <summary>
        /// Tests that whatever holds no such add-on is converted exactly as it is stored.
        /// </summary>
        /// <param name="value">The stored value.</param>
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("plain text with an \"image\"")]
        [InlineData("{ broken \"image\"")]
        [InlineData("plain text with a \"latex\"")]
        [InlineData("{ broken \"latex\"")]
        [InlineData("""{"version":1,"doc":{"type":"doc","children":[{"type":"p","children":[{"type":"image","children":[],"attrs":{"src":"/a.png"}}]}]}}""")]
        public void WithoutMissingAddOn(string value)
        {
            Assert.Same(value, PicturePdfAddon.Adopt(value));
            Assert.Same(value, WrittenFormulas.ToLatex(value));
        }

        /// <summary>
        /// Returns the pictures drawn in the file of a description of one node.
        /// </summary>
        /// <param name="node">The node.</param>
        /// <returns>Their width, height and distance from the left, in points.</returns>
        private static List<(float Width, float Height, float X)> Pictures(string node)
        {
            var file = new File(PdfObjectExportFormat.ToPdf(Record(Document(Node("p", Text("before")), node))));

            float Number(Capture value) => float.Parse(value.Value, CultureInfo.InvariantCulture);

            return [.. Regex.Matches(file.Raw, @"([\d.]+) 0 0 ([\d.]+) ([\d.-]+) [\d.-]+ cm /\w+ Do").Select(x => (Number(x.Groups[1]), Number(x.Groups[2]), Number(x.Groups[3])))];
        }

        /// <summary>
        /// Writes a black picture.
        /// </summary>
        private static byte[] Png(int width, int height)
        {
            static byte[] Chunk(string type, byte[] data)
            {
                var length = new byte[4];

                BinaryPrimitives.WriteInt32BigEndian(length, data.Length);

                // nobody here reads the checksum
                return [.. length, .. Encoding.ASCII.GetBytes(type), .. data, 0, 0, 0, 0];
            }

            var header = new byte[13];

            BinaryPrimitives.WriteInt32BigEndian(header, width);
            BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
            (header[8], header[9]) = (8, 2);

            using var pixels = new System.IO.MemoryStream();

            using (var stream = new ZLibStream(pixels, CompressionLevel.Fastest, true))
            {
                stream.Write(new byte[height * (width * 3 + 1)]);
            }

            return [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, .. Chunk("IHDR", header), .. Chunk("IDAT", pixels.ToArray()), .. Chunk("IEND", [])];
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
