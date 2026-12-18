using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebUI.WebXlsx;

namespace KleeneStar.Core.WebReport
{
    /// <summary>
    /// Writes the rows of a table as a file a spreadsheet opens: CSV (<see cref="CsvDocument"/>)
    /// or an Excel workbook (<see cref="XlsxWorkbook"/>).
    /// </summary>
    /// <remarks>
    /// <para>
    /// The values are typed: a number, a date or a boolean lands in a workbook as such, so it can
    /// be sorted and calculated with; CSV writes them invariant (<c>1234.5</c>,
    /// <c>2026-12-18 09:30</c>, <c>true</c>), so the file reads the same whatever the reader's
    /// language. Text is never a formula: the workbook stores it as text, and CSV prefixes a cell
    /// that would start one (<see cref="CsvDocument"/>).
    /// </para>
    /// <para>
    /// CSV is separated by the list separator of the request's culture - a semicolon for the
    /// languages whose decimal mark is the comma, as their spreadsheets expect - unless the
    /// request names one (<c>delimiter=semicolon</c> or <c>comma</c>).
    /// </para>
    /// </remarks>
    public static class TableExport
    {
        /// <summary>
        /// The request parameter naming the format of an export.
        /// </summary>
        public const string Parameter = "export";

        /// <summary>
        /// The format CSV.
        /// </summary>
        public const string Csv = "csv";

        /// <summary>
        /// The format Excel workbook.
        /// </summary>
        public const string Xlsx = "xlsx";

        /// <summary>
        /// The most rows one export writes, as many as an insight's export.
        /// </summary>
        public const int MaxRows = 200_000;

        /// <summary>
        /// Reads the format a request asks for.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns><see cref="Csv"/>, <see cref="Xlsx"/>, or <see langword="null"/> when the request asks for no export.</returns>
        public static string FormatOf(IRequest request)
        {
            var value = request?.GetParameter(Parameter)?.Value?.Trim();

            return string.Equals(value, Csv, StringComparison.OrdinalIgnoreCase) ? Csv
                : string.Equals(value, Xlsx, StringComparison.OrdinalIgnoreCase) ? Xlsx
                : null;
        }

        /// <summary>
        /// Writes the rows in the format the request asks for and answers them as a download.
        /// </summary>
        /// <param name="format"><see cref="Csv"/> or <see cref="Xlsx"/>.</param>
        /// <param name="name">The file name without extension; it names the sheet of a workbook, too.</param>
        /// <param name="headers">The column headers.</param>
        /// <param name="rows">The rows, each with one value per header.</param>
        /// <param name="request">The request, whose culture and parameters choose the CSV separator.</param>
        /// <returns>The download.</returns>
        public static IResponse ToResponse
        (
            string format,
            string name,
            IReadOnlyList<string> headers,
            IEnumerable<IReadOnlyList<object>> rows,
            IRequest request
        )
        {
            var fileName = string.IsNullOrWhiteSpace(name) ? "export" : name.Trim();

            return string.Equals(format, Xlsx, StringComparison.OrdinalIgnoreCase)
                ? ToWorkbook(fileName, headers, rows).ToResponse($"{fileName}.{Xlsx}")
                : ToCsv(headers, rows, DelimiterOf(request)).ToResponse($"{fileName}.{Csv}");
        }

        /// <summary>
        /// Writes the rows as CSV.
        /// </summary>
        /// <param name="headers">The column headers.</param>
        /// <param name="rows">The rows.</param>
        /// <param name="delimiter">The separator.</param>
        /// <returns>The document.</returns>
        public static CsvDocument ToCsv(IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<object>> rows, char delimiter)
        {
            var document = new CsvDocument(delimiter);

            document.Row(headers ?? []);

            foreach (var row in rows ?? [])
            {
                document.Row((row ?? []).Select(Text));
            }

            return document;
        }

        /// <summary>
        /// Writes the rows as a workbook of one sheet: the header row bold, frozen and filtered,
        /// the columns as wide as their content.
        /// </summary>
        /// <param name="name">The name of the sheet and the title of the workbook.</param>
        /// <param name="headers">The column headers.</param>
        /// <param name="rows">The rows.</param>
        /// <returns>The workbook.</returns>
        public static XlsxWorkbook ToWorkbook(string name, IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<object>> rows)
        {
            var columns = headers ?? [];
            var workbook = new XlsxWorkbook();
            workbook.Properties.Title = name;

            var sheet = workbook.AddWorksheet(SheetName(name));
            var data = new List<IEnumerable<object>> { columns.Select(x => (object)Limit(x)) };

            data.AddRange((rows ?? []).Select(row => (row ?? []).Select(Cell)));

            sheet.SetData(data);

            if (columns.Count > 0)
            {
                var lastColumn = columns.Count - 1;

                sheet.Range(0, 0, 0, lastColumn).SetStyle(XlsxStyle.Default.WithBold().WithFill("#e9ecef"));
                sheet.Freeze(rows: 1);
                sheet.AutoFilter = new XlsxAutoFilter(XlsxReference.Range(0, 0, Math.Max(0, data.Count - 1), lastColumn));
                sheet.AutoFitColumns();
            }

            return workbook;
        }

        /// <summary>
        /// Reads the separator of a CSV export: the one the request names, else the list
        /// separator of its culture.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>A comma or a semicolon.</returns>
        public static char DelimiterOf(IRequest request)
        {
            var value = request?.GetParameter("delimiter")?.Value?.Trim();

            if (!string.IsNullOrEmpty(value))
            {
                return CsvDocument.DelimiterOf(request);
            }

            return request?.Culture?.TextInfo.ListSeparator?.Trim() == ";" ? ';' : ',';
        }

        /// <summary>
        /// Returns the CSV text of a value.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <returns>The text; empty for <see langword="null"/>.</returns>
        public static string Text(object value)
        {
            return value switch
            {
                null => string.Empty,
                string text => text,
                bool flag => flag ? "true" : "false",
                DateTime date => date.TimeOfDay == TimeSpan.Zero
                    ? date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                    : date.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
                _ => value.ToString()
            };
        }

        /// <summary>
        /// Returns the value a workbook cell takes: typed values as they are, text within the
        /// length a cell holds.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <returns>The cell value.</returns>
        private static object Cell(object value)
        {
            return value switch
            {
                null => null,
                string text => Limit(text),
                bool or DateTime or decimal or double or float or int or long => value,
                _ => Limit(Text(value))
            };
        }

        /// <summary>
        /// Cuts a text to the length a workbook cell holds.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <returns>The text, at most <see cref="XlsxCell.MaxTextLength"/> characters long.</returns>
        private static string Limit(string text)
        {
            return text is { Length: > XlsxCell.MaxTextLength } ? text[..XlsxCell.MaxTextLength] : text;
        }

        /// <summary>
        /// Returns a sheet name Excel accepts: without the characters it refuses, at most 31
        /// characters long, not blank.
        /// </summary>
        /// <param name="name">The wanted name.</param>
        /// <returns>The sheet name.</returns>
        private static string SheetName(string name)
        {
            var clean = new string([.. (name ?? string.Empty).Where(x => !char.IsControl(x) && x is not ('[' or ']' or ':' or '*' or '?' or '/' or '\\'))])
                .Trim()
                .Trim('\'');

            if (clean.Length > 31)
            {
                clean = clean[..31].TrimEnd('\'');
            }

            return string.IsNullOrWhiteSpace(clean) || string.Equals(clean, "History", StringComparison.OrdinalIgnoreCase)
                ? "Export"
                : clean;
        }
    }
}
