using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace KleeneStar.Core.WebExpression
{
    /// <summary>
    /// Translates between a condition of the block editor (WebExpress's
    /// <c>ControlFormItemInputBlocks</c>: rules of operand, operator and value, or a free
    /// expression) and an expression of the flow language (<see cref="FlowExpression"/>).
    /// </summary>
    public static class ConditionExpression
    {
        /// <summary>
        /// The operators of a rule, by the key the editor stores: how each is written as an
        /// expression and whether it takes a value.
        /// </summary>
        public static readonly IReadOnlyList<(string Key, string Label, bool Unary)> Operators =
        [
            ("eq", "kleenestar.core:condition.op.eq", false),
            ("ne", "kleenestar.core:condition.op.ne", false),
            ("contains", "kleenestar.core:condition.op.contains", false),
            ("notcontains", "kleenestar.core:condition.op.notcontains", false),
            ("startswith", "kleenestar.core:condition.op.startswith", false),
            ("endswith", "kleenestar.core:condition.op.endswith", false),
            ("lt", "kleenestar.core:condition.op.lt", false),
            ("le", "kleenestar.core:condition.op.le", false),
            ("gt", "kleenestar.core:condition.op.gt", false),
            ("ge", "kleenestar.core:condition.op.ge", false),
            ("empty", "kleenestar.core:condition.op.empty", true),
            ("notempty", "kleenestar.core:condition.op.notempty", true)
        ];

        private static readonly Dictionary<string, string> Comparisons = new(StringComparer.Ordinal)
        {
            ["="] = "eq",
            ["!="] = "ne",
            ["<"] = "lt",
            ["<="] = "le",
            [">"] = "gt",
            [">="] = "ge"
        };

        private static readonly Dictionary<string, string> Functions = new(StringComparer.OrdinalIgnoreCase)
        {
            ["contains"] = "contains",
            ["startsWith"] = "startswith",
            ["endsWith"] = "endswith"
        };

        private static readonly Regex Number = new(@"^-?\d+(\.\d+)?$", RegexOptions.CultureInvariant);

        /// <summary>
        /// Writes a condition of the editor as an expression.
        /// </summary>
        /// <param name="condition">The condition: rules or an expression.</param>
        /// <returns>The expression; <c>true</c> for a condition without rules.</returns>
        public static string ToExpression(JsonNode condition)
        {
            if (condition is not JsonObject value)
            {
                return condition is JsonValue text && text.TryGetValue<string>(out var raw) && !string.IsNullOrWhiteSpace(raw) ? raw.Trim() : "true";
            }

            if (string.Equals(Str(value["mode"]), "expression", StringComparison.OrdinalIgnoreCase))
            {
                var expression = Str(value["expression"]).Trim();

                return expression.Length == 0 ? "true" : expression;
            }

            var any = string.Equals(Str(value["match"]), "any", StringComparison.OrdinalIgnoreCase);
            var terms = (value["rules"] as JsonArray ?? [])
                .OfType<JsonObject>()
                .Select(Term)
                .Where(x => x is not null)
                .ToList();

            return terms.Count == 0 ? "true" : string.Join(any ? " or " : " and ", terms);
        }

        /// <summary>
        /// Reads an expression as a condition of the editor: rules where it is a chain of
        /// comparisons, the expression itself otherwise.
        /// </summary>
        /// <param name="expression">The expression.</param>
        /// <returns>The condition.</returns>
        public static JsonObject ToCondition(FlowExpression expression)
        {
            var root = expression?.Root;
            var any = root is BinaryNode { Operator: "or" };
            var terms = new List<FlowNode>();

            if (root is not null)
            {
                Flatten(root, any ? "or" : "and", terms);
            }

            var rules = new JsonArray();

            foreach (var term in terms)
            {
                var rule = Rule(term);

                if (rule is null)
                {
                    rules = null;
                    break;
                }

                rules.Add(rule);
            }

            // a literal true is the condition without rules the editor writes
            if (root is LiteralNode { Value: true })
            {
                rules = [];
            }

            return rules is null
                ? new JsonObject { ["mode"] = "expression", ["match"] = "all", ["rules"] = new JsonArray(), ["expression"] = expression?.Text ?? string.Empty }
                : new JsonObject { ["mode"] = "rules", ["match"] = any ? "any" : "all", ["rules"] = rules, ["expression"] = string.Empty };
        }

        /// <summary>
        /// Collects the terms of a chain of one operator.
        /// </summary>
        private static void Flatten(FlowNode node, string op, List<FlowNode> terms)
        {
            if (node is BinaryNode binary && binary.Operator == op)
            {
                Flatten(binary.Left, op, terms);
                Flatten(binary.Right, op, terms);

                return;
            }

            terms.Add(node);
        }

        /// <summary>
        /// Reads a term as a rule, or returns <see langword="null"/> for a term no rule can say.
        /// </summary>
        private static JsonObject Rule(FlowNode term)
        {
            switch (term)
            {
                case BinaryNode binary when Comparisons.TryGetValue(binary.Operator, out var op)
                    && Path(binary.Left) is { } left && Literal(binary.Right) is { } right:
                    return NewRule(left, op, right);

                case CallNode call when call.Arguments.Count == 1 && Path(call.Arguments[0]) is { } operand
                    && (call.Function.Equals("isEmpty", StringComparison.OrdinalIgnoreCase) || call.Function.Equals("isNotEmpty", StringComparison.OrdinalIgnoreCase)):
                    return NewRule(operand, call.Function.Equals("isEmpty", StringComparison.OrdinalIgnoreCase) ? "empty" : "notempty", string.Empty);

                case CallNode call when call.Arguments.Count == 2 && Functions.TryGetValue(call.Function, out var function)
                    && Path(call.Arguments[0]) is { } subject && Literal(call.Arguments[1]) is { } value:
                    return NewRule(subject, function, value);

                case UnaryNode { Operator: "not", Operand: CallNode call } when call.Arguments.Count == 2
                    && call.Function.Equals("contains", StringComparison.OrdinalIgnoreCase)
                    && Path(call.Arguments[0]) is { } subject && Literal(call.Arguments[1]) is { } value:
                    return NewRule(subject, "notcontains", value);

                default:
                    return null;
            }
        }

        /// <summary>
        /// Returns a rule.
        /// </summary>
        private static JsonObject NewRule(string left, string op, string right)
        {
            return new JsonObject { ["left"] = left, ["op"] = op, ["right"] = right };
        }

        /// <summary>
        /// Writes a rule as a term, or returns <see langword="null"/> for a rule without operand.
        /// </summary>
        private static string Term(JsonObject rule)
        {
            var left = Str(rule["left"]).Trim();
            var op = Str(rule["op"]).Trim().ToLowerInvariant();
            var right = Quote(Str(rule["right"]));

            if (left.Length == 0)
            {
                return null;
            }

            return op switch
            {
                "ne" => $"{left} != {right}",
                "lt" => $"{left} < {right}",
                "le" => $"{left} <= {right}",
                "gt" => $"{left} > {right}",
                "ge" => $"{left} >= {right}",
                "contains" => $"contains({left}, {right})",
                "notcontains" => $"not contains({left}, {right})",
                "startswith" => $"startsWith({left}, {right})",
                "endswith" => $"endsWith({left}, {right})",
                "empty" => $"isEmpty({left})",
                "notempty" => $"isNotEmpty({left})",
                _ => $"{left} = {right}"
            };
        }

        /// <summary>
        /// Reads a path of names and members, such as <c>object.assignee.username</c>.
        /// </summary>
        private static string Path(FlowNode node)
        {
            return node switch
            {
                NameNode name => name.Name,
                MemberNode member when Path(member.Target) is { } target => $"{target}.{member.Member}",
                _ => null
            };
        }

        /// <summary>
        /// Reads a literal as the text a rule shows; a text that would be written back as
        /// another type (a number in quotes) is no rule's value.
        /// </summary>
        private static string Literal(FlowNode node)
        {
            return node switch
            {
                LiteralNode { Value: string text } when !Number.IsMatch(text) && text is not ("true" or "false") => text,
                LiteralNode { Value: decimal number } => number.ToString(CultureInfo.InvariantCulture),
                LiteralNode { Value: bool flag } => flag ? "true" : "false",
                _ => null
            };
        }

        /// <summary>
        /// Writes the value of a rule as a literal: a number or a truth value as itself, any
        /// other text in quotes.
        /// </summary>
        private static string Quote(string value)
        {
            var text = value.Trim();

            if (Number.IsMatch(text) || text is "true" or "false")
            {
                return text;
            }

            return "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n") + "\"";
        }

        /// <summary>
        /// Reads a node as text.
        /// </summary>
        private static string Str(JsonNode node)
        {
            return node is JsonValue value
                ? value.TryGetValue<string>(out var text) ? text : value.ToJsonString()
                : string.Empty;
        }
    }
}
