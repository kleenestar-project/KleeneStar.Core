using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebExpression;
using KleeneStar.Core.WebManager;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WebDataImport
{
    /// <summary>
    /// What the block editor of the mapping offers, what a new mapping starts with and how a
    /// mapping reads on the page of its import.
    /// </summary>
    public static class ImportBlocks
    {
        private const string Prefix = "kleenestar.core:import.block";

        /// <summary>
        /// Returns the attributes a mapping can fill, with the column names that suggest them.
        /// </summary>
        /// <param name="fields">The fields of the class an import can fill.</param>
        /// <returns>The targets.</returns>
        public static IReadOnlyList<(string Target, string Label, bool Required, string[] Names)> Targets(IEnumerable<Field> fields)
        {
            return
            [
                (ImportManager.SummaryTarget, "kleenestar.core:import.target.summary", true, ["summary", "title", "titel", "name", "zusammenfassung", "subject"]),
                (ImportManager.DescriptionTarget, "kleenestar.core:import.target.description", false, ["description", "beschreibung", "text"]),
                (ImportManager.AssigneeTarget, "kleenestar.core:import.target.assignee", false, ["assignee", "bearbeiter", "owner"]),
                .. fields.Select(x => (ImportManager.FieldTarget + x.Id, x.Name, x.Required, new[] { x.Name }))
            ];
        }

        /// <summary>
        /// Returns the mapping a new import starts with: the columns named like an attribute,
        /// and a block still to be completed for every required attribute without one.
        /// </summary>
        /// <param name="targets">The attributes.</param>
        /// <param name="columns">The columns of the source.</param>
        /// <returns>The tree as JSON.</returns>
        public static string Propose(IEnumerable<(string Target, string Label, bool Required, string[] Names)> targets, IReadOnlyList<string> columns)
        {
            var blocks = targets
                .Select(x => (x.Target, x.Required, Column: x.Names.Select(n => columns.FirstOrDefault(c => string.Equals(c, n, StringComparison.OrdinalIgnoreCase))).FirstOrDefault(c => c is not null)))
                .Where(x => x.Required || x.Column is not null)
                .Select(x => (JsonNode)ImportMapping.Assignment(x.Target, x.Column ?? string.Empty))
                .ToArray();

            return new JsonArray(blocks).ToJsonString();
        }

        /// <summary>
        /// Fills the editor with the types, operands, operators and insertions of a source.
        /// </summary>
        /// <param name="input">The editor.</param>
        /// <param name="targets">The attributes.</param>
        /// <param name="columns">The columns of the source with the text they are offered by.</param>
        /// <param name="leave">The i18n prefix of the blocks that leave a row out, for a source
        /// whose rows are called otherwise; <c>null</c> for the import's own.</param>
        public static void Configure
        (
            ControlFormItemInputBlocks input,
            IReadOnlyList<(string Target, string Label, bool Required, string[] Names)> targets,
            IReadOnlyList<(string Column, string Text)> columns,
            string leave = null
        )
        {
            var category = "kleenestar.core:import.category.map";

            ControlFormItemInputBlockField Target()
            {
                var field = new ControlFormItemInputBlockField("target", $"{Prefix}.target", TypeBlockField.Select) { Required = true };

                field.Options.AddRange(targets.Select(x => new ControlFormItemInputBlockOption(x.Target, x.Label)));

                return field;
            }

            ControlFormItemInputBlockField Column()
            {
                var field = new ControlFormItemInputBlockField("column", $"{Prefix}.column", TypeBlockField.Select) { Required = true };

                field.Options.AddRange(columns.Select(x => new ControlFormItemInputBlockOption(x.Column, x.Text)));

                return field;
            }

            ControlFormItemInputBlockType Type(string key, IIcon icon, string group, string summary = null)
            {
                return new ControlFormItemInputBlockType(key, $"{Prefix}.{key}.label")
                {
                    Description = $"{Prefix}.{key}.description",
                    Category = group,
                    Icon = icon,
                    Summary = summary ?? $"{Prefix}.{key}.summary"
                };
            }

            var assign = Type(ImportMapping.Assign, new IconArrowRightToBracket(), category);

            assign.Fields.Add(Target());
            assign.Fields.Add(Column());
            assign.Fields.Add(new ControlFormItemInputBlockField("fallback", $"{Prefix}.fallback"));

            var compose = Type(ImportMapping.Compose, new IconFont(), category);

            compose.Fields.Add(Target());
            compose.Fields.Add(new ControlFormItemInputBlockField("value", $"{Prefix}.value") { Required = true, Insertions = true, Help = $"{Prefix}.value.help" });

            var translation = Type(ImportMapping.Translate, new IconRightLeft(), category);
            var other = new ControlFormItemInputBlockField("other", $"{Prefix}.other", TypeBlockField.Select) { Default = "keep", Required = true };

            other.Options.Add(new ControlFormItemInputBlockOption("keep", $"{Prefix}.other.keep"));
            other.Options.Add(new ControlFormItemInputBlockOption("empty", $"{Prefix}.other.empty"));
            other.Options.Add(new ControlFormItemInputBlockOption("reject", $"{Prefix}.other.reject"));
            translation.Fields.Add(Target());
            translation.Fields.Add(Column());
            translation.Fields.Add(new ControlFormItemInputBlockField("table", $"{Prefix}.table", TypeBlockField.Multiline) { Required = true, Help = $"{Prefix}.table.help" });
            translation.Fields.Add(other);

            ControlFormItemInputBlockType Leave(string key, IIcon icon)
            {
                var type = Type(key, icon, "kleenestar.core:flow.category", $"{Prefix}.message.summary");

                if (leave is not null)
                {
                    type = new ControlFormItemInputBlockType(key, $"{leave}.{key}.label")
                    {
                        Description = $"{leave}.{key}.description",
                        Category = type.Category,
                        Icon = icon,
                        Summary = type.Summary
                    };
                }

                type.Fields.Add(new ControlFormItemInputBlockField("message", $"{Prefix}.message") { Insertions = true });

                return type;
            }

            input.Add
            (
                assign,
                compose,
                translation,
                FlowBlockTypes.Decision("kleenestar.core:flow.category"),
                FlowBlockTypes.Variable("kleenestar.core:flow.category"),
                Leave(ImportMapping.Skip, new IconForwardStep()),
                Leave(ImportMapping.Reject, new IconBan())
            );

            foreach (var (column, _) in columns)
            {
                var path = ImportMapping.Path(column);

                input.Operands.Add(new ControlFormItemInputBlockOption(path, column, $"{Prefix}.columns"));
                input.Insertions.Add(new ControlFormItemInputBlockOption($"{{{{{path}}}}}", column, $"{Prefix}.columns"));
            }

            foreach (var (key, label, unary) in ConditionExpression.Operators)
            {
                input.Operators.Add(new ControlFormItemInputBlockOption(key, label) { Unary = unary });
            }
        }

        /// <summary>
        /// Returns the steps of a mapping as rows of a table: what is filled, from where and
        /// under which condition.
        /// </summary>
        /// <param name="tree">The stored mapping.</param>
        /// <param name="attribute">Names an attribute.</param>
        /// <param name="translate">Translates a key.</param>
        /// <returns>The rows.</returns>
        public static IEnumerable<(string Attribute, string Source, string Condition)> Describe(string tree, Func<string, string> attribute, Func<string, string> translate)
        {
            var blocks = JsonNode.Parse(ImportMapping.Normalize(tree)) as JsonArray ?? [];

            return Describe(blocks, string.Empty, attribute, translate);
        }

        private static IEnumerable<(string, string, string)> Describe(JsonArray blocks, string condition, Func<string, string> attribute, Func<string, string> translate)
        {
            foreach (var block in blocks.OfType<JsonObject>())
            {
                var fields = block["fields"] as JsonObject ?? [];
                var type = block["type"]?.ToString();

                string Field(string name) => fields[name]?.ToString() ?? string.Empty;

                switch (type)
                {
                    case ImportMapping.Assign:
                        yield return (attribute(Field("target")), Field("column"), condition);
                        break;

                    case ImportMapping.Compose:
                        yield return (attribute(Field("target")), Field("value"), condition);
                        break;

                    case ImportMapping.Translate:
                        yield return (attribute(Field("target")), $"{Field("column")} ({translate("kleenestar.core:import.mapping.translated")})", condition);
                        break;

                    case FlowBlockTypes.Let:
                        yield return (Field("variable"), Field("expression"), condition);
                        break;

                    case ImportMapping.Skip:
                    case ImportMapping.Reject:
                        yield return (translate($"{Prefix}.{type}.label"), Field("message"), condition);
                        break;

                    case FlowBlockTypes.If:
                        foreach (var branch in (block["branches"] as JsonArray ?? []).OfType<JsonObject>())
                        {
                            var own = branch["key"]?.ToString() == "else"
                                ? translate("kleenestar.core:import.mapping.otherwise")
                                : ConditionExpression.ToExpression((branch["fields"] as JsonObject)?["condition"]);
                            var inner = condition.Length == 0 ? own : $"{condition} · {own}";

                            foreach (var row in Describe(branch["blocks"] as JsonArray ?? [], inner, attribute, translate))
                            {
                                yield return row;
                            }
                        }

                        break;
                }
            }
        }
    }
}
