using KleeneStar.Core.WebManager;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace KleeneStar.Core.WebDataImport
{
    /// <summary>
    /// The values of the import wizard: how they are read from a payload and written from a
    /// definition.
    /// </summary>
    public static class ImportForm
    {
        /// <summary>Marks a payload that carries the settings step.</summary>
        public const string SourcePart = "part_source";

        /// <summary>Marks a payload that carries the mapping step.</summary>
        public const string MappingPart = "part_mapping";

        public const string Manual = "manual";
        public const string Daily = "daily";
        public const string Weekly = "weekly";

        /// <summary>The intervals offered, in minutes.</summary>
        public static int[] Intervals { get; } = [15, 30, 60, 360, 720];

        /// <summary>
        /// Reads a posted payload as text values; a list becomes one value separated by semicolons.
        /// </summary>
        public static Dictionary<string, string> Values(IReadOnlyDictionary<string, JsonElement> payload)
        {
            static string Text(JsonElement value) => value.ValueKind switch
            {
                JsonValueKind.String => value.GetString(),
                JsonValueKind.Null or JsonValueKind.Undefined => null,
                JsonValueKind.Array => string.Join(";", value.EnumerateArray().Select(Text)),
                _ => value.GetRawText()
            };

            return (payload ?? new Dictionary<string, JsonElement>())
                .GroupBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(x => x.Key, x => Text(x.Last().Value), StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Returns the frequency a definition is scheduled with.
        /// </summary>
        public static string Frequency(ImportDefinition definition)
        {
            return definition.Schedule switch
            {
                ImportScheduleKind.Daily => Daily,
                ImportScheduleKind.Weekly => Weekly,
                ImportScheduleKind.Interval => definition.IntervalMinutes.ToString(CultureInfo.InvariantCulture),
                _ => Manual
            };
        }

        /// <summary>
        /// Returns the values of the form of a definition.
        /// </summary>
        public static Dictionary<string, string> Of(ImportDefinition definition)
        {
            var data = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["id"] = definition.Id.ToString(),
                ["name"] = definition.Name,
                ["classId"] = definition.ClassId.ToString(),
                ["sourceType"] = definition.SourceType,
                ["keyColumn"] = definition.KeyColumn ?? string.Empty,
                ["behavior"] = definition.Behavior.ToString(),
                ["frequency"] = Frequency(definition),
                ["time"] = definition.TimeOfDay ?? string.Empty,
                ["weekday"] = definition.Weekday.ToString(),
                ["state"] = definition.Enabled ? "active" : "disabled"
            };

            foreach (var (key, value) in ImportManager.ReadMap(definition.Settings))
            {
                data["setting_" + key] = value;
            }

            foreach (var (target, column) in ImportManager.ReadMap(definition.Mapping))
            {
                data["map_" + (target.StartsWith(ImportManager.FieldTarget, StringComparison.OrdinalIgnoreCase) ? target[ImportManager.FieldTarget.Length..] : target)] = column;
            }

            return data;
        }

        /// <summary>
        /// Takes the values a payload carries. A step the payload does not carry leaves its part
        /// of the definition as it is.
        /// </summary>
        public static void Apply(ImportDefinition definition, IReadOnlyDictionary<string, string> payload, Workspace workspace)
        {
            string Value(string key) => payload.GetValueOrDefault(key);

            if (Value("name") is { } name)
            {
                definition.Name = name.Trim();
            }

            if ((payload.ContainsKey(SourcePart) || payload.Keys.Any(x => x.StartsWith("setting_", StringComparison.OrdinalIgnoreCase)))
                && CoreHub.ImportSourceManager.Get(definition.SourceType) is { } source)
            {
                // only what the source asks for is stored, and a choice only when it is offered
                var settings = new Dictionary<string, string>();

                foreach (var setting in source.Settings(workspace))
                {
                    var value = Value("setting_" + setting.Key);

                    if (!string.IsNullOrWhiteSpace(value)
                        && (setting.Type != ImportSettingType.Choice || setting.Choices.Any(x => x.Value == value)))
                    {
                        settings[setting.Key] = value.Trim();
                    }
                }

                definition.Settings = JsonSerializer.Serialize(settings);
            }

            if (payload.ContainsKey(MappingPart) || payload.ContainsKey("keyColumn"))
            {
                var mapping = payload
                    .Where(x => x.Key.StartsWith("map_", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(x.Value))
                    .ToDictionary
                    (
                        x => Guid.TryParse(x.Key[4..], out var field) ? ImportManager.FieldTarget + field : x.Key[4..].ToLowerInvariant(),
                        x => x.Value
                    );

                definition.Mapping = JsonSerializer.Serialize(mapping);
                definition.KeyColumn = Value("keyColumn");
            }

            var frequency = Value("frequency");

            if (int.TryParse(frequency, NumberStyles.Integer, CultureInfo.InvariantCulture, out var minutes))
            {
                definition.Schedule = ImportScheduleKind.Interval;
                definition.IntervalMinutes = minutes;
            }
            else if (!string.IsNullOrWhiteSpace(frequency))
            {
                definition.Schedule = frequency == Daily ? ImportScheduleKind.Daily
                    : frequency == Weekly ? ImportScheduleKind.Weekly
                    : ImportScheduleKind.Manual;
            }

            if (!string.IsNullOrWhiteSpace(Value("time")))
            {
                definition.TimeOfDay = Value("time").Trim();
            }

            if (Enum.TryParse<DayOfWeek>(Value("weekday"), true, out var weekday) && Enum.IsDefined(weekday))
            {
                definition.Weekday = weekday;
            }

            if (Enum.TryParse<ImportBehavior>(Value("behavior"), true, out var behavior) && Enum.IsDefined(behavior))
            {
                definition.Behavior = behavior;
            }

            if (!string.IsNullOrWhiteSpace(Value("state")))
            {
                definition.Enabled = !string.Equals(Value("state"), "disabled", StringComparison.OrdinalIgnoreCase);
            }
        }
    }
}
