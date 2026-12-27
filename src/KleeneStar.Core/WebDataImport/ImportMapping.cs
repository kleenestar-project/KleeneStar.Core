using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebExpression;
using KleeneStar.Core.WebManager;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace KleeneStar.Core.WebDataImport
{
    /// <summary>
    /// The mapping of an import: a tree of blocks, edited with WebExpress's block editor, that
    /// says which attribute of an object is filled with what, row by row.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The tree is what an import stores (<c>ImportDefinition.Mapping</c>). Its blocks assign a
    /// column, compose a value from a text with expressions, translate values by a table,
    /// remember a value, decide, and leave a row out. An expression reads the row as
    /// <c>row.name</c> or <c>row["Serial number"]</c> and the values remembered before it.
    /// </para>
    /// <para>
    /// An attribute no block assigns on the way a row takes is left as it is; an assignment of a
    /// blank value empties it. A later assignment of the same attribute wins. A mapping stored
    /// before the tree (an object of target and column) is read as one assignment per entry.
    /// </para>
    /// </remarks>
    public sealed class ImportMapping
    {
        /// <summary>The block type that fills an attribute with a column.</summary>
        public const string Assign = "assign";

        /// <summary>The block type that fills an attribute with a composed text.</summary>
        public const string Compose = "compose";

        /// <summary>The block type that fills an attribute with a column translated by a table.</summary>
        public const string Translate = "translate";

        /// <summary>The block type that leaves a row out.</summary>
        public const string Skip = "skip";

        /// <summary>The block type that refuses a row.</summary>
        public const string Reject = "reject";

        /// <summary>The name of the row in expressions.</summary>
        public const string Row = "row";

        private static readonly Regex Identifier = new("^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.CultureInvariant);

        private readonly List<Node> _nodes;
        private readonly HashSet<string> _targets = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _columns = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<ImportMessage> _problems = [];

        /// <summary>Gets the attributes some block fills.</summary>
        public IReadOnlySet<string> Targets => _targets;

        /// <summary>Gets the columns the blocks and their expressions read.</summary>
        public IReadOnlySet<string> Columns => _columns;

        /// <summary>Gets what is wrong with the tree, naming the steps.</summary>
        public IReadOnlyList<ImportMessage> Problems => _problems;

        private ImportMapping(string tree)
        {
            var check = new FlowCheck
            {
                Roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Row },
                Member = (root, name) =>
                {
                    if (string.Equals(root, Row, StringComparison.OrdinalIgnoreCase))
                    {
                        _columns.Add(name);
                    }
                }
            };

            _nodes = Read(ParseTree(tree), string.Empty, check);
        }

        /// <summary>
        /// Reads a stored mapping.
        /// </summary>
        /// <param name="stored">The stored text. May be null.</param>
        /// <returns>The mapping.</returns>
        public static ImportMapping Parse(string stored)
        {
            return new ImportMapping(Normalize(stored));
        }

        /// <summary>
        /// Returns a stored mapping as a tree; the former object of target and column becomes
        /// one assignment per entry.
        /// </summary>
        /// <param name="stored">The stored text. May be null.</param>
        /// <returns>The tree as JSON; an empty list for nothing readable.</returns>
        public static string Normalize(string stored)
        {
            if (string.IsNullOrWhiteSpace(stored))
            {
                return "[]";
            }

            if (stored.TrimStart().StartsWith('['))
            {
                return stored;
            }

            var blocks = ImportManager.ReadMap(stored)
                .Where(x => !string.IsNullOrWhiteSpace(x.Value))
                .Select(x => (JsonNode)Assignment(x.Key, x.Value))
                .ToArray();

            return new JsonArray(blocks).ToJsonString();
        }

        /// <summary>
        /// Returns the block that fills an attribute with a column.
        /// </summary>
        /// <param name="target">The attribute.</param>
        /// <param name="column">The column.</param>
        /// <returns>The block.</returns>
        public static JsonObject Assignment(string target, string column)
        {
            return new JsonObject
            {
                ["type"] = Assign,
                ["fields"] = new JsonObject { ["target"] = target, ["column"] = column, ["fallback"] = string.Empty },
                ["branches"] = new JsonArray()
            };
        }

        /// <summary>
        /// Returns how an expression names a column: <c>row.name</c>, or <c>row["a b"]</c> for a
        /// name that is no identifier.
        /// </summary>
        /// <param name="column">The column.</param>
        /// <returns>The path.</returns>
        public static string Path(string column)
        {
            return Identifier.IsMatch(column)
                ? $"{Row}.{column}"
                : $"{Row}[\"{column.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"]";
        }

        /// <summary>
        /// Computes what a row fills.
        /// </summary>
        /// <param name="row">The cells by column.</param>
        /// <param name="columns">All columns of the source, so a row lacking a cell reads it as blank.</param>
        /// <param name="workspaceId">The workspace of the import.</param>
        /// <returns>The values by attribute.</returns>
        /// <exception cref="ImportException">A block refuses the row or an expression fails.</exception>
        public ImportRowResult Apply(IReadOnlyDictionary<string, string> row, IEnumerable<string> columns, Guid workspaceId = default)
        {
            // a column the source lacks must not read as blank: that would empty an attribute
            var cells = new FlowMap { Strict = true };

            foreach (var column in columns)
            {
                cells[column] = string.Empty;
            }

            foreach (var (column, value) in row)
            {
                cells[column] = value ?? string.Empty;
            }

            var run = new Run(cells, workspaceId);

            try
            {
                Execute(_nodes, run);
            }
            catch (ImportException)
            {
                throw;
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or FormatException or OverflowException or RegexMatchTimeoutException)
            {
                throw new ImportException("expression", ex.Message);
            }

            return new ImportRowResult(run.Values, run.Skipped, run.Message);
        }

        private static void Execute(IEnumerable<Node> nodes, Run run)
        {
            foreach (var node in nodes)
            {
                if (run.Skipped)
                {
                    return;
                }

                node.Execute(run);
            }
        }

        private static JsonArray ParseTree(string tree)
        {
            try
            {
                return JsonNode.Parse(tree) as JsonArray ?? [];
            }
            catch (JsonException)
            {
                return [];
            }
        }

        private List<Node> Read(JsonArray blocks, string path, FlowCheck check)
        {
            var nodes = new List<Node>();
            var index = 0;

            foreach (var block in blocks.OfType<JsonObject>())
            {
                index++;

                var step = path.Length == 0 ? index.ToString() : $"{path}.{index}";
                var fields = block["fields"] as JsonObject ?? [];
                var branches = (block["branches"] as JsonArray ?? []).OfType<JsonObject>().ToList();

                string Field(string name) => Text(fields[name]).Trim();

                // a missing required value is told, and the block does nothing
                bool Complete(params string[] names)
                {
                    if (names.All(x => Field(x).Length > 0))
                    {
                        return true;
                    }

                    _problems.Add(ImportMessage.Problem("step", step));

                    return false;
                }

                switch (Text(block["type"]))
                {
                    case Assign when Complete("target", "column"):
                        {
                            var target = Field("target");
                            var column = Field("column");
                            var fallback = Field("fallback");

                            _targets.Add(target);
                            _columns.Add(column);
                            nodes.Add(new Node(run =>
                            {
                                var value = run.Cell(column);

                                run.Values[target] = value.Length > 0 ? value : fallback;
                            }));
                            break;
                        }

                    case Compose when Complete("target", "value"):
                        {
                            var target = Field("target");
                            var template = Parsed(step, () => FlowTemplate.Parse(Text(fields["value"])));

                            _targets.Add(target);

                            if (template is null)
                            {
                                break;
                            }

                            foreach (var expression in template.Expressions)
                            {
                                Report(step, expression.Check(check));
                            }

                            nodes.Add(new Node(run =>
                            {
                                var value = template.Render(run.Evaluation());

                                // a rendered text is cut at the limit, and a cut value is not stored
                                run.Values[target] = value.Length < FlowValues.MaxText || !template.IsComputed
                                    ? value.Trim()
                                    : throw new ImportException("toolong", FlowValues.MaxText.ToString());
                            }));
                            break;
                        }

                    case Translate when Complete("target", "column", "table"):
                        {
                            var target = Field("target");
                            var column = Field("column");
                            var other = Field("other");
                            var table = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

                            foreach (var line in Text(fields["table"]).Split('\n'))
                            {
                                var equals = line.IndexOf('=');

                                if (equals >= 0)
                                {
                                    table[line[..equals].Trim()] = line[(equals + 1)..].Trim();
                                }
                                else if (line.Trim().Length > 0)
                                {
                                    _problems.Add(ImportMessage.Problem("table", step, line.Trim()));
                                }
                            }

                            _targets.Add(target);
                            _columns.Add(column);
                            nodes.Add(new Node(run =>
                            {
                                var value = run.Cell(column);

                                if (table.TryGetValue(value, out var translated))
                                {
                                    run.Values[target] = translated;
                                }
                                else if (value.Length == 0 || other == "empty")
                                {
                                    run.Values[target] = string.Empty;
                                }
                                else
                                {
                                    run.Values[target] = other != "reject" ? value : throw new ImportException("untranslated", value);
                                }
                            }));
                            break;
                        }

                    case FlowBlockTypes.Let when Complete("variable", "expression"):
                        {
                            var variable = Field("variable");
                            var expression = Parsed(step, () => FlowExpression.Parse(Field("expression")));

                            if (!Identifier.IsMatch(variable) || string.Equals(variable, Row, StringComparison.OrdinalIgnoreCase))
                            {
                                _problems.Add(ImportMessage.Problem("syntax", step, variable));
                                break;
                            }

                            if (expression is not null)
                            {
                                Report(step, expression.Check(check));
                                nodes.Add(new Node(run => run.Variables[variable] = expression.Evaluate(run.Evaluation())));
                            }

                            check.Declare(variable);
                            break;
                        }

                    case FlowBlockTypes.If:
                        {
                            var choices = new List<(FlowExpression Condition, List<Node> Body)>();
                            var number = 0;
                            var before = check.Variables;
                            HashSet<string> after = null;
                            var otherwise = false;

                            foreach (var branch in branches)
                            {
                                number++;

                                // a branch knows what was remembered before the decision, not in its siblings
                                check.Restore(before);

                                var condition = Text(branch["key"]) == "else"
                                    ? null
                                    : Parsed(step, () => FlowExpression.Parse(ConditionExpression.ToExpression((branch["fields"] as JsonObject)?["condition"])));

                                if (condition is not null)
                                {
                                    Report(step, condition.Check(check));
                                }
                                else if (Text(branch["key"]) != "else")
                                {
                                    continue;
                                }

                                var body = branch["blocks"] as JsonArray ?? [];

                                choices.Add((condition, Read(body, $"{step}.{number}", check)));
                                otherwise |= condition is null;

                                // a way that leaves the row never reaches the steps after the decision
                                if (body.OfType<JsonObject>().Any(x => Text(x["type"]) is Skip or Reject))
                                {
                                    continue;
                                }

                                if (after is null)
                                {
                                    after = new HashSet<string>(check.Variables, StringComparer.OrdinalIgnoreCase);
                                }
                                else
                                {
                                    after.IntersectWith(check.Variables);
                                }
                            }

                            // only what every way remembers is known afterwards; without "else" a
                            // row may take none of them
                            check.Restore(otherwise && after is not null ? after : before);

                            nodes.Add(new Node(run =>
                            {
                                var chosen = choices.FirstOrDefault(x => x.Condition is null || FlowValues.IsTrue(x.Condition.Evaluate(run.Evaluation())));

                                if (chosen.Body is not null)
                                {
                                    Execute(chosen.Body, run);
                                }
                            }));
                            break;
                        }

                    case Skip:
                    case Reject:
                        {
                            var refuse = Text(block["type"]) == Reject;
                            var message = Parsed(step, () => FlowTemplate.Parse(Field("message")));

                            if (message is null)
                            {
                                break;
                            }

                            foreach (var expression in message.Expressions)
                            {
                                Report(step, expression.Check(check));
                            }

                            nodes.Add(new Node(run =>
                            {
                                var text = message.Render(run.Evaluation()).Trim();

                                if (refuse)
                                {
                                    throw new ImportException("rejected", text);
                                }

                                run.Skipped = true;
                                run.Message = text;
                            }));
                            break;
                        }

                    case Assign:
                    case Compose:
                    case Translate:
                    case FlowBlockTypes.Let:
                        break;

                    default:
                        _problems.Add(ImportMessage.Problem("step", step));
                        break;
                }
            }

            return nodes;
        }

        private T Parsed<T>(string step, Func<T> parse)
            where T : class
        {
            try
            {
                return parse();
            }
            catch (FlowSyntaxException ex)
            {
                _problems.Add(ImportMessage.Problem("syntax", step, ex.Message));

                return null;
            }
        }

        private void Report(string step, IEnumerable<string> found)
        {
            _problems.AddRange(found.Select(x => ImportMessage.Problem("syntax", step, x)));
        }

        private static string Text(JsonNode node)
        {
            return node is JsonValue value
                ? value.TryGetValue<string>(out var text) ? text ?? string.Empty : value.ToJsonString()
                : string.Empty;
        }

        private sealed class Node(Action<Run> execute)
        {
            public void Execute(Run run) => execute(run);
        }

        private sealed class Run(FlowMap cells, Guid workspaceId)
        {
            public Dictionary<string, string> Values { get; } = new(StringComparer.OrdinalIgnoreCase);

            public Dictionary<string, object> Variables { get; } = new(StringComparer.OrdinalIgnoreCase);

            public bool Skipped { get; set; }

            public string Message { get; set; }

            // the cell as it is: the length limit of the expressions is none of a plain assignment
            public string Cell(string column) => (cells.GetValueOrDefault(column) as string)?.Trim() ?? string.Empty;

            public FlowEvaluation Evaluation()
            {
                return new FlowEvaluation(name => string.Equals(name, Row, StringComparison.OrdinalIgnoreCase)
                    ? (true, cells)
                    : Variables.TryGetValue(name, out var value) ? (true, value) : (false, null))
                {
                    WorkspaceId = workspaceId
                };
            }
        }
    }

    /// <summary>
    /// What a mapping makes of a row.
    /// </summary>
    /// <param name="Values">The values by attribute; an attribute that is not named stays as it is.</param>
    /// <param name="Skipped">Whether a block leaves the row out.</param>
    /// <param name="Message">Why, when the block says.</param>
    public sealed record ImportRowResult(IReadOnlyDictionary<string, string> Values, bool Skipped, string Message);
}
