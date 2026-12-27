using WebExpress.WebCore.WebIcon;
using KleeneStar.Model.Entities;
using WebExpress.WebUI.WebIcon;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace KleeneStar.Core.WebDataImport.Sources
{
    /// <summary>
    /// Imports from JSON: an array of objects, at the root or at a dotted path. Members of
    /// nested objects become columns named <c>outer.inner</c>; an array of values becomes one
    /// cell separated by semicolons.
    /// </summary>
    public sealed class JsonImportSource : IImportSource
    {
        /// <summary>Gets the key stored with an import.</summary>
        public string Key => "json";

        /// <summary>Gets the i18n key of the name.</summary>
        public string Name => "kleenestar.core:import.source.json";

        /// <summary>Gets the i18n key of the description.</summary>
        public string Description => "kleenestar.core:import.source.json.description";

        /// <summary>Gets the position among the sources.</summary>
        public int Order => 20;

        /// <summary>Gets the icon of the source.</summary>
        public IIcon Icon => new IconFileCode();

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
                new ImportSetting { Key = "path", Label = "kleenestar.core:import.setting.path", Help = "kleenestar.core:import.setting.path.help" }
            ];
        }

        /// <summary>
        /// Reads the rows.
        /// </summary>
        /// <param name="context">The context of the read.</param>
        /// <returns>The columns and rows.</returns>
        public ImportData Read(ImportSourceContext context)
        {
            return Parse(ImportContent.Read(context), context.Value("path"));
        }

        /// <summary>
        /// Parses JSON text.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="path">The dotted path to the array, or null for the root.</param>
        /// <returns>The columns and rows.</returns>
        /// <exception cref="ImportException">The text is no JSON or holds no array there.</exception>
        public static ImportData Parse(string text, string path)
        {
            JsonDocument document;

            try
            {
                document = JsonDocument.Parse(text ?? string.Empty);
            }
            catch (JsonException ex)
            {
                throw new ImportException("json", ex.Message);
            }

            using (document)
            {
                var element = document.RootElement;

                foreach (var part in (path ?? string.Empty).Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(part, out element))
                    {
                        throw new ImportException("path", path);
                    }
                }

                if (element.ValueKind != JsonValueKind.Array)
                {
                    throw new ImportException("path", path ?? "$");
                }

                var columns = new List<string>();
                var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var rows = new List<IReadOnlyDictionary<string, string>>();

                foreach (var item in element.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Object))
                {
                    var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

                    Flatten(item, string.Empty, row);

                    columns.AddRange(row.Keys.Where(known.Add));
                    rows.Add(row);
                }

                return new ImportData { Columns = columns, Rows = rows };
            }
        }

        private static void Flatten(JsonElement element, string prefix, Dictionary<string, string> row)
        {
            foreach (var property in element.EnumerateObject())
            {
                var name = prefix + property.Name;

                if (property.Value.ValueKind == JsonValueKind.Object)
                {
                    Flatten(property.Value, name + ".", row);
                }
                else
                {
                    row[name] = property.Value.ValueKind == JsonValueKind.Array
                        ? string.Join(";", property.Value.EnumerateArray().Select(Scalar))
                        : Scalar(property.Value);
                }
            }
        }

        private static string Scalar(JsonElement value)
        {
            return value.ValueKind switch
            {
                JsonValueKind.String => value.GetString(),
                JsonValueKind.Null or JsonValueKind.Undefined => string.Empty,
                _ => value.GetRawText()
            };
        }
    }
}
