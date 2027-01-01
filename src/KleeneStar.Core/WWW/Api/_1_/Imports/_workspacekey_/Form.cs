using WebExpress.WebCore.WebIcon;
using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebDataImport;
using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Api._1_.Imports._workspacekey_
{
    /// <summary>
    /// Renders the steps of the import wizard that follow from the answers before them: the
    /// settings of the source, the mapping of its columns, the schedule and its time.
    /// </summary>
    [Title("kleenestar.core:import.manage.title")]
    [Cache]
    public sealed class Form : IRestApi
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Form()
        {
        }

        /// <summary>
        /// Renders a step.
        /// </summary>
        /// <param name="request">The request, carrying the answers so far.</param>
        /// <returns>The step; 204 when there is nothing to ask.</returns>
        [Method(RequestMethod.POST)]
        public IResponse Load(IRequest request)
        {
            var refusal = JsonApi.Authorize(request, out var workspace);

            if (refusal is not null)
            {
                return refusal;
            }

            var posted = ImportForm.Values(JsonApi.Read<Dictionary<string, JsonElement>>(request));
            var existing = JsonApi.ParseId(posted.GetValueOrDefault("id")) is Guid id ? CoreHub.ImportManager.GetImport(id) : null;

            if (existing is not null && existing.WorkspaceId != workspace.Id)
            {
                return new ResponseNotFound();
            }

            var definition = existing ?? new ImportDefinition
            {
                WorkspaceId = workspace.Id,
                ClassId = JsonApi.ParseId(posted.GetValueOrDefault("classId")) ?? Guid.Empty,
                SourceType = posted.GetValueOrDefault("sourceType"),
                TimeOfDay = "02:00"
            };
            var source = CoreHub.ImportSourceManager.Get(definition.SourceType);

            // the fields of a class of another workspace are not told
            if (source is null || CoreHub.ClassManager.GetClass(definition.ClassId)?.WorkspaceId != workspace.Id)
            {
                return new ResponseNoContent();
            }

            // what was entered wins over what is stored
            var values = existing is null ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) : ImportForm.Of(existing);

            foreach (var (key, value) in posted)
            {
                values[key] = value;
            }

            string Translate(string key) => I18N.Translate(request, key);

            FormPartIds.Begin(request.GetParameter("part")?.Value switch { "source" => 1, "mapping" => 2, "schedule" => 3, _ => 4 });

            var renderContext = new RenderControlFormContext(null, null, request as Request, null);
            var group = new ControlFormItemGroupVertical();
            var texts = new List<(ControlFormItemInputText Input, string Value)>();
            var blocks = new List<(ControlFormItemInputBlocks Input, string Value)>();
            string problem = null;

            switch (request.GetParameter("part")?.Value)
            {
                case "source":
                    SourceItems(group, texts, source, workspace, values, Translate);
                    break;

                case "mapping":
                    problem = MappingItems(group, blocks, definition, posted, values, workspace, Translate);
                    break;

                case "schedule":
                    ScheduleItems(group, values, Translate);
                    break;

                case "time":
                    var frequency = values.GetValueOrDefault("frequency");

                    if (frequency != ImportForm.Daily && frequency != ImportForm.Weekly)
                    {
                        return new ResponseNoContent();
                    }

                    TimeItems(group, frequency, values, request.Culture);
                    break;

                default:
                    return new ResponseNoContent();
            }

            foreach (var (input, value) in texts)
            {
                renderContext.SetValue(input, new ControlFormInputValueString(value));
            }

            foreach (var (input, value) in blocks)
            {
                renderContext.SetValue(input, new ControlFormInputValueString(value));
            }

            var html = problem is null
                ? group.Render(renderContext, null)?.ToString() ?? string.Empty
                : Refusal(problem);

            if (request.GetParameter("part")?.Value == "source" && definition.SourceType == ImportUpload.SourceType)
            {
                html = ImportUpload.Zone(workspace, null).Render(renderContext, null) + html;
            }

            return new ResponseOK { Content = Encoding.UTF8.GetBytes(html) }
                .AddHeaderContentType("text/html; charset=utf-8");
        }

        private static void SourceItems
        (
            ControlFormItemGroupVertical group,
            List<(ControlFormItemInputText, string)> texts,
            IImportSource source,
            Workspace workspace,
            IReadOnlyDictionary<string, string> values,
            Func<string, string> translate
        )
        {
            group.Items.Add(new PresetHiddenInput("import-part-source") { Name = _ => ImportForm.SourcePart, Value = _ => "1" });

            foreach (var setting in source.Settings(workspace))
            {
                var name = "setting_" + setting.Key;
                var value = values.GetValueOrDefault(name) ?? string.Empty;

                if (setting.Type == ImportSettingType.Choice)
                {
                    if (setting.Choices.Count == 0)
                    {
                        group.Items.Add(new ControlFormItemStaticText() { Label = _ => setting.Label, Text = _ => "kleenestar.core:import.choices.none", Classes = ["text-danger"] });
                    }

                    // a mandatory choice starts on the first entry
                    var chosen = value.Length == 0 && setting.Required ? setting.Choices.FirstOrDefault().Value ?? string.Empty : value;

                    group.Items.Add(Selection(name, setting.Label, setting.Help, setting.Required, chosen,
                        [.. setting.Choices.Select(x => (x.Value, translate(x.Label), (IIcon)null))]));

                    continue;
                }

                var input = new ControlFormItemInputText("import-setting-" + setting.Key)
                {
                    Name = _ => name,
                    Label = _ => setting.Label,
                    Help = _ => setting.Help,
                    Required = _ => setting.Required,
                    Format = _ => setting.Type == ImportSettingType.Multiline ? TypeEditTextFormat.Multiline : TypeEditTextFormat.Default
                };

                texts.Add((input, value));
                group.Items.Add(input);
            }
        }

        /// <summary>
        /// Shows why the step cannot be answered, the way a form shows its errors, and keeps the
        /// wizard on it: an empty value the form requires.
        /// </summary>
        private static string Refusal(string problem)
        {
            var alert = new HtmlElementTextContentDiv(new HtmlText(problem)) { Class = "alert alert-danger" }
                .AddUserAttribute("role", "alert");
            var blocker = new HtmlElementFieldInput()
            {
                Type = "hidden",
                Name = "import_blocked"
            }
                .AddUserAttribute("data-wx-required", "true")
                .AddUserAttribute("data-wx-required-message", problem);

            return alert.ToString() + blocker;
        }

        /// <returns>Why the source cannot be read, or null.</returns>
        private static string MappingItems
        (
            ControlFormItemGroupVertical group,
            List<(ControlFormItemInputBlocks, string)> blocks,
            ImportDefinition definition,
            IReadOnlyDictionary<string, string> posted,
            Dictionary<string, string> values,
            Workspace workspace,
            Func<string, string> translate
        )
        {
            var context = $"{definition.ClassId:N}:{definition.SourceType}";

            // what was chosen for another class or source does not carry over
            if (posted.TryGetValue(ImportForm.MappingPart, out var marker) && marker != context)
            {
                foreach (var key in new[] { ImportForm.Mapping, "keyColumn" })
                {
                    values.Remove(key);
                }
            }

            var draft = new ImportDefinition
            {
                WorkspaceId = workspace.Id,
                ClassId = definition.ClassId,
                SourceType = definition.SourceType,
                Settings = definition.Settings
            };
            var settings = posted.Where(x => x.Key.StartsWith("setting_", StringComparison.OrdinalIgnoreCase) || x.Key == ImportForm.SourcePart)
                .ToDictionary(x => x.Key, x => x.Value, StringComparer.OrdinalIgnoreCase);

            ImportForm.Apply(draft, settings, workspace);

            ImportData data;

            try
            {
                data = CoreHub.ImportManager.Read(draft);

                var found = string.Format(CultureInfo.InvariantCulture, translate("kleenestar.core:import.wizard.mapping.found"), data.Columns.Count, data.Rows.Count);

                group.Items.Add(new ControlFormItemStaticText() { Text = _ => found, Classes = ["text-secondary"] });
            }
            catch (ImportException ex)
            {
                // without the columns there is nothing to choose from
                return ex.Problem.Text(translate);
            }

            var targets = ImportBlocks.Targets(ClassFields.Active(definition.ClassId).Where(ImportValueConverter.Supports));
            var stored = values.GetValueOrDefault(ImportForm.Mapping);

            // every offered column with a value of the first row that has one
            string Example(string column) => data.Rows.Take(20).Select(x => x.GetValueOrDefault(column)).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x));

            // a column chosen before stays offered, even when the source no longer has it
            var columns = data.Columns
                .Concat(ImportMapping.Parse(stored).Columns)
                .Append(values.GetValueOrDefault("keyColumn"))
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            var items = columns.Select(column =>
            {
                var example = Example(column)?.ReplaceLineEndings(" ");
                var text = example is null
                    ? column
                    : $"{column} - {translate("kleenestar.core:import.wizard.mapping.example")} {(example.Length > 40 ? example[..40] + "…" : example)}";

                return (column, text);
            }).ToList();

            var keyColumn = values.GetValueOrDefault("keyColumn")
                ?? new[] { "id", "key", "nr", "number", "nummer" }.Select(n => columns.FirstOrDefault(c => string.Equals(c, n, StringComparison.OrdinalIgnoreCase))).FirstOrDefault(c => c is not null)
                ?? string.Empty;

            group.Items.Add(new PresetHiddenInput("import-part-mapping") { Name = _ => ImportForm.MappingPart, Value = _ => context });
            group.Items.Add(Selection("keyColumn", "kleenestar.core:import.key", "kleenestar.core:import.key.help", true, keyColumn,
                [.. items.Select(x => (x.column, x.text, (IIcon)null))]));

            var input = new ControlFormItemInputBlocks("import-mapping")
            {
                Name = _ => ImportForm.Mapping,
                Label = _ => "kleenestar.core:import.mapping",
                Help = _ => "kleenestar.core:import.mapping.help",
                Placeholder = _ => "kleenestar.core:import.mapping.empty"
            };

            ImportBlocks.Configure(input, targets, items);
            blocks.Add((input, stored ?? ImportBlocks.Propose(targets, data.Columns)));
            group.Items.Add(input);

            return null;
        }

        private static void ScheduleItems(ControlFormItemGroupVertical group, IReadOnlyDictionary<string, string> values, Func<string, string> translate)
        {
            var frequency = values.GetValueOrDefault("frequency") ?? ImportForm.Manual;
            var minutes = ImportForm.Intervals.Select(x => x.ToString(CultureInfo.InvariantCulture)).ToList();

            // an interval set elsewhere stays offered
            if (int.TryParse(frequency, out _) && !minutes.Contains(frequency))
            {
                minutes.Add(frequency);
            }

            (string, string, IIcon)[] frequencies =
            [
                (ImportForm.Manual, translate("kleenestar.core:import.schedule.manual"), new IconPlay()),
                .. minutes.Select(x => (x, string.Format(CultureInfo.InvariantCulture, translate("kleenestar.core:import.schedule.every"), x), (IIcon)new IconArrowsRotate())),
                (ImportForm.Daily, translate("kleenestar.core:import.schedule.daily"), new IconClock()),
                (ImportForm.Weekly, translate("kleenestar.core:import.schedule.weekly"), new IconCalendar())
            ];

            group.Items.Add(Selection("frequency", "kleenestar.core:import.schedule", "kleenestar.core:import.schedule.help", true, frequency, frequencies));
            group.Items.Add(Selection("behavior", "kleenestar.core:import.behavior", "kleenestar.core:import.behavior.help", true,
                values.GetValueOrDefault("behavior") ?? nameof(ImportBehavior.CreateAndUpdate),
                (nameof(ImportBehavior.CreateAndUpdate), translate("kleenestar.core:import.behavior.both"), new IconArrowsRotate()),
                (nameof(ImportBehavior.CreateOnly), translate("kleenestar.core:import.behavior.create"), new IconPlus()),
                (nameof(ImportBehavior.UpdateOnly), translate("kleenestar.core:import.behavior.update"), new IconPen())));
            group.Items.Add(Selection("state", "kleenestar.core:import.state", "kleenestar.core:import.state.help", true,
                values.GetValueOrDefault("state") ?? "active",
                ("active", translate("kleenestar.core:import.state.active"), ChoiceIcon.State("active")),
                ("disabled", translate("kleenestar.core:import.state.disabled"), ChoiceIcon.State("disabled"))));
        }

        private static void TimeItems(ControlFormItemGroupVertical group, string frequency, IReadOnlyDictionary<string, string> values, CultureInfo culture)
        {
            var format = culture ?? CultureInfo.InvariantCulture;

            if (frequency == ImportForm.Weekly)
            {
                // the week starts with the day the reader's culture starts it with
                var days = Enumerable.Range(0, 7)
                    .Select(x => (DayOfWeek)(((int)format.DateTimeFormat.FirstDayOfWeek + x) % 7))
                    .Select(x => (x.ToString(), format.DateTimeFormat.GetDayName(x), (IIcon)null))
                    .ToArray();

                group.Items.Add(Selection("weekday", "kleenestar.core:import.weekday", null, true, values.GetValueOrDefault("weekday") ?? nameof(DayOfWeek.Monday), days));
            }

            var time = values.GetValueOrDefault("time") is { Length: > 0 } stored ? stored : "02:00";
            var times = Enumerable.Range(0, 48)
                .Select(x => TimeSpan.FromMinutes(x * 30).ToString(@"hh\:mm", CultureInfo.InvariantCulture))
                .Append(time)
                .Distinct()
                .Order(StringComparer.Ordinal)
                .Select(x => (x, x, (IIcon)null))
                .ToArray();

            group.Items.Add(Selection("time", "kleenestar.core:import.time", "kleenestar.core:import.time.help", true, time, times));
        }

        private static PresetInputSelection Selection(string name, string label, string help, bool required, string value, params (string Value, string Text, IIcon Icon)[] items)
        {
            var selection = new PresetInputSelection("import-" + name.Replace('_', '-'), value)
            {
                Name = _ => name,
                Label = _ => label,
                Help = _ => help,
                Required = _ => required,
                StickySelection = _ => required
            };

            foreach (var (id, text, icon) in items)
            {
                selection.Add(new ControlFormItemInputSelectionItem(id) { Text = _ => text, Icon = _ => icon });
            }

            return selection;
        }
    }
}
