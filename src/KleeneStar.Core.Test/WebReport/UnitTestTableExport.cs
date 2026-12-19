using KleeneStar.Core.WebReport;
using System.IO.Compression;
using System.Text;
using WebExpress.WebUI.WebXlsx;

namespace KleeneStar.Core.Test.WebReport
{
    /// <summary>
    /// Tests the file export of the object tables: CSV with invariant typed values and an Excel
    /// workbook whose header is filtered and whose values keep their types.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestTableExport
    {
        /// <summary>
        /// Typed values are written invariant, so a CSV reads the same in every language; a date
        /// without time of day is written as a date.
        /// </summary>
        [Fact]
        public void Text_WritesTypedValuesInvariant()
        {
            Assert.Equal(string.Empty, TableExport.Text(null));
            Assert.Equal("1234.5", TableExport.Text(1234.5m));
            Assert.Equal("true", TableExport.Text(true));
            Assert.Equal("2026-12-18", TableExport.Text(new DateTime(2026, 12, 18)));
            Assert.Equal("2026-12-18 09:30", TableExport.Text(new DateTime(2026, 12, 18, 9, 30, 0)));
            Assert.Equal("plain", TableExport.Text("plain"));
        }

        /// <summary>
        /// The CSV starts with the headers and defuses a cell a spreadsheet would run.
        /// </summary>
        [Fact]
        public void Csv_WritesHeadersAndRows()
        {
            var csv = TableExport.ToCsv
            (
                ["Key", "Summary", "Estimate"],
                [["DEV-1", "=cmd()", 3m], ["DEV-2", null, null]],
                ';'
            ).ToString();

            Assert.Equal("Key;Summary;Estimate\r\nDEV-1;'=cmd();3\r\nDEV-2;;\r\n", csv);
        }

        /// <summary>
        /// The format is read from the request parameter, case ignored; any other value asks for
        /// no export.
        /// </summary>
        [Fact]
        public void FormatOf_WithoutRequest_IsNoExport()
        {
            Assert.Null(TableExport.FormatOf(null));
        }

        /// <summary>
        /// The workbook holds one sheet named after the export, the headers as text, a number as
        /// a number, the header row filtered and frozen; a text longer than a cell holds is cut
        /// rather than refused.
        /// </summary>
        [Fact]
        public void Workbook_WritesSheetWithFilterAndTypes()
        {
            var workbook = TableExport.ToWorkbook
            (
                "DEV/issue: [all]",
                ["Key", "Estimate", "Description"],
                [["DEV-1", 3.5m, new string('x', XlsxCell.MaxTextLength + 10)]]
            );

            using var archive = new ZipArchive(new MemoryStream(workbook.ToArray()), ZipArchiveMode.Read);

            var book = Read(archive, "xl/workbook.xml");
            var sheet = Read(archive, "xl/worksheets/sheet1.xml");
            var strings = Read(archive, "xl/sharedStrings.xml");

            Assert.Contains("name=\"DEVissue all\"", book, StringComparison.Ordinal);
            Assert.Contains("<autoFilter ref=\"A1:C2\"", sheet, StringComparison.Ordinal);
            Assert.Contains("<pane", sheet, StringComparison.Ordinal);
            Assert.Contains("<v>3.5</v>", sheet, StringComparison.Ordinal);
            Assert.Contains(">Estimate<", strings, StringComparison.Ordinal);
            Assert.DoesNotContain(new string('x', XlsxCell.MaxTextLength + 1), strings, StringComparison.Ordinal);
        }

        /// <summary>
        /// The download of a workbook is named as an Excel file and typed as one.
        /// </summary>
        [Fact]
        public void Workbook_DownloadIsNamed()
        {
            var response = TableExport.ToResponse(TableExport.Xlsx, "DEV-issue", ["Key"], [["DEV-1"]], null);

            Assert.Contains("DEV-issue.xlsx", response.Header.ContentDisposition, StringComparison.Ordinal);
            Assert.Contains("spreadsheetml", response.Header.ContentType, StringComparison.Ordinal);
        }

        /// <summary>
        /// Reads a part of the package as text.
        /// </summary>
        /// <param name="archive">The package.</param>
        /// <param name="name">The part name.</param>
        /// <returns>The text of the part.</returns>
        private static string Read(ZipArchive archive, string name)
        {
            var entry = archive.GetEntry(name);

            Assert.NotNull(entry);

            using var reader = new StreamReader(entry.Open(), Encoding.UTF8);

            return reader.ReadToEnd();
        }
    }
}
