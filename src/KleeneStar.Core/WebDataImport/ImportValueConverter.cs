using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebManager;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace KleeneStar.Core.WebDataImport
{
    /// <summary>
    /// Brings a cell of a source into the stored form of a field.
    /// </summary>
    public static class ImportValueConverter
    {
        /// <summary>
        /// Checks whether an import can fill a field. A workflow state changes only through a
        /// transition; files, pictures, secrets and calendar references are not imported.
        /// </summary>
        /// <param name="field">The field.</param>
        /// <returns>True when it can be mapped.</returns>
        public static bool Supports(Field field)
        {
            return field.FieldType is not (FieldType.Workflow or FieldType.Attachment or FieldType.Avatar or FieldType.Password
                or FieldType.Calendar or FieldType.CalendarRange or FieldType.DateRange or FieldType.Range or FieldType.Move
                or FieldType.Cascading or FieldType.CascadingReference);
        }

        /// <summary>
        /// Converts a cell.
        /// </summary>
        /// <param name="field">The field.</param>
        /// <param name="text">The cell.</param>
        /// <returns>The stored value; empty for a blank cell.</returns>
        /// <exception cref="ImportException">The cell is no value of the field.</exception>
        public static string Convert(Field field, string text)
        {
            var value = text?.Trim() ?? string.Empty;

            if (value.Length == 0)
            {
                return string.Empty;
            }

            ImportException Refuse() => new("value", field.Name, value);

            switch (field.FieldType)
            {
                case FieldType.Number:
                case FieldType.Rating:
                case FieldType.Slider:
                    return decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var number)
                        || decimal.TryParse(value, NumberStyles.Number, CultureInfo.GetCultureInfo("de-DE"), out number)
                            ? number.ToString(CultureInfo.InvariantCulture)
                            : throw Refuse();

                case FieldType.Date:
                    // ISO first; a day written the German way is the other common export
                    return DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var date)
                        && value.Length >= 10 && value[4] == '-'
                        || DateTime.TryParseExact(value, ["d.M.yyyy", "d.M.yyyy H:mm", "d.M.yyyy H:mm:ss"], CultureInfo.InvariantCulture, DateTimeStyles.None, out date)
                            ? date.ToString("o", CultureInfo.InvariantCulture)
                            : throw Refuse();

                case FieldType.Boolean:
                    return value.ToLowerInvariant() switch
                    {
                        "true" or "yes" or "1" or "on" or "ja" or "wahr" or "x" => "true",
                        "false" or "no" or "0" or "off" or "nein" or "falsch" => "false",
                        _ => throw Refuse()
                    };

                case FieldType.Selection:
                case FieldType.Choice:
                case FieldType.Radio:
                case FieldType.Tile:
                    {
                        if (field.Options is not { Count: > 0 })
                        {
                            return value;
                        }

                        var parts = field.Cardinality == FieldCardinality.Multiple ? Split(value) : [value];

                        return string.Join(";", parts.Select(part => field.Options.FirstOrDefault(x => string.Equals(x, part, StringComparison.OrdinalIgnoreCase)) ?? throw Refuse()));
                    }

                case FieldType.Tag:
                    return string.Join(",", Split(value));

                case FieldType.Priority:
                    return ObjectFormLayout.ResolveFieldPriorities(field)
                        .FirstOrDefault(x => string.Equals(x.Name, value, StringComparison.OrdinalIgnoreCase))?.Name ?? throw Refuse();

                case FieldType.User:
                    return string.Join(";", (field.Cardinality == FieldCardinality.Multiple ? Split(value) : [value])
                        .Select(part => IdentityResolver.Resolve(part)?.Id.ToString() ?? throw Refuse()));

                case FieldType.Reference:
                    return string.Join(";", Split(value)
                        .Select(part => CoreHub.ObjectManager.GetObjectByKey(part)?.Id.ToString() ?? throw Refuse()));

                case FieldType.RichText:
                    return ProseText.ForStorage(value);

                default:
                    return value;
            }
        }

        private static List<string> Split(string value)
        {
            return [.. value.Split([';', ','], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)];
        }
    }
}
