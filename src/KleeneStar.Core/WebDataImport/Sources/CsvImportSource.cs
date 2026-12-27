using WebExpress.WebCore.WebIcon;
using KleeneStar.Model.Entities;
using WebExpress.WebUI.WebIcon;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace KleeneStar.Core.WebDataImport.Sources
{
    /// <summary>
    /// Imports from CSV: the first line names the columns.
    /// </summary>
    public sealed class CsvImportSource : IImportSource
    {
        /// <inheritdoc cref="IImportSource.Key"/>
        public string Key => "csv";

        /// <summary>Gets the i18n key of the name.</summary>
        public string Name => "kleenestar.core:import.source.csv";

        /// <summary>Gets the i18n key of the description.</summary>
        public string Description => "kleenestar.core:import.source.csv.description";

        /// <summary>Gets the position among the sources.</summary>
        public int Order => 10;

        /// <summary>Gets the icon of the source.</summary>
        public IIcon Icon => new IconFileCsv();

        /// <summary>
        /// Returns the settings the source asks for.
        /// </summary>
        /// <param name="workspace">The workspace.</param>
        /// <returns>The settings.</returns>
        public IReadOnlyList<ImportSetting> Settings(Workspace workspace)
        {
            return
            [
                .. ImportContent.Settings(),
                new ImportSetting
                {
                    Key = "delimiter",
                    Label = "kleenestar.core:import.setting.delimiter",
                    Type = ImportSettingType.Choice,
                    Choices =
                    [
                        ("auto", "kleenestar.core:import.setting.delimiter.auto"),
                        (";", "kleenestar.core:import.setting.delimiter.semicolon"),
                        (",", "kleenestar.core:import.setting.delimiter.comma"),
                        ("tab", "kleenestar.core:import.setting.delimiter.tab")
                    ]
                }
            ];
        }

        /// <summary>
        /// Reads the rows.
        /// </summary>
        /// <param name="context">The context of the read.</param>
        /// <returns>The columns and rows.</returns>
        public ImportData Read(ImportSourceContext context)
        {
            return Parse(ImportContent.Read(context), context.Value("delimiter"));
        }

        /// <summary>
        /// Parses CSV text with quoted fields (RFC 4180).
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="delimiter">The delimiter, <c>tab</c>, or <c>auto</c>/null to tell it from the header.</param>
        /// <returns>The columns and rows.</returns>
        /// <exception cref="ImportException">There is no header or a column name repeats.</exception>
        public static ImportData Parse(string text, string delimiter)
        {
            text ??= string.Empty;

            var separator = delimiter switch
            {
                "tab" => '\t',
                null or "" or "auto" => Detect(text),
                _ => delimiter[0]
            };
            var records = new List<List<string>>();
            var record = new List<string>();
            var field = new StringBuilder();
            var quoted = false;

            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];

                if (quoted)
                {
                    if (c != '"')
                    {
                        field.Append(c);
                    }
                    else if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        quoted = false;
                    }
                }
                else if (c == '"' && field.Length == 0)
                {
                    quoted = true;
                }
                else if (c == separator)
                {
                    record.Add(field.ToString());
                    field.Clear();
                }
                else if (c == '\n' || c == '\r')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                    {
                        i++;
                    }

                    record.Add(field.ToString());
                    field.Clear();
                    records.Add(record);
                    record = [];
                }
                else
                {
                    field.Append(c);
                }
            }

            if (field.Length > 0 || record.Count > 0)
            {
                record.Add(field.ToString());
                records.Add(record);
            }

            records.RemoveAll(x => x.All(string.IsNullOrWhiteSpace));

            if (records.Count == 0)
            {
                throw new ImportException("empty");
            }

            var columns = records[0].Select(x => x.Trim()).ToList();
            var duplicate = columns.Where(x => x.Length > 0).GroupBy(x => x, StringComparer.OrdinalIgnoreCase).FirstOrDefault(x => x.Count() > 1);

            if (duplicate is not null)
            {
                throw new ImportException("columns", duplicate.Key);
            }

            var rows = records.Skip(1).Select(values =>
            {
                var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

                for (var i = 0; i < columns.Count; i++)
                {
                    if (columns[i].Length > 0)
                    {
                        row[columns[i]] = i < values.Count ? values[i] : string.Empty;
                    }
                }

                return (IReadOnlyDictionary<string, string>)row;
            }).ToList();

            return new ImportData { Columns = [.. columns.Where(x => x.Length > 0)], Rows = rows };
        }

        /// <summary>
        /// Tells the delimiter from the header line: the candidate it holds most often.
        /// </summary>
        private static char Detect(string text)
        {
            var header = text.Split('\n', 2)[0];

            return new[] { ';', ',', '\t' }.OrderByDescending(c => header.Count(x => x == c)).First();
        }
    }
}
