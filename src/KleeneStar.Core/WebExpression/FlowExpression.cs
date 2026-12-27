using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace KleeneStar.Core.WebExpression
{
    /// <summary>
    /// An expression of the flow language: what an <c>if</c> asks, what a <c>let</c> binds, what
    /// a <c>{{…}}</c> of an action's argument prints.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The language is small, typed by use and free of side effects: literals (<c>12</c>,
    /// <c>"text"</c>, <c>'text'</c>, <c>true</c>, <c>false</c>, <c>null</c>), names
    /// (<c>object</c>, <c>changes</c>, a variable), members (<c>object.assignee.email</c>,
    /// <c>object.Impact</c>), indexes (<c>changes["Priority"]</c>, <c>list[0]</c>), calls
    /// (<c>upper(object.summary)</c>, written as well as <c>object.summary.upper()</c> or
    /// <c>object.summary.upper</c>), arithmetic (<c>+ - * / %</c>), comparisons
    /// (<c>= == != &lt;&gt; &lt; &lt;= &gt; &gt;=</c>), <c>and</c>, <c>or</c>, <c>not</c> and the
    /// fallback <c>??</c>.
    /// </para>
    /// <para>
    /// It has no loops, no assignment and no access to anything but the values the flow hands
    /// it: a rule runs unattended under another identity, and what it can compute has to be
    /// explainable and checkable when it is saved. An evaluation that visits too many nodes is
    /// stopped (<see cref="FlowEvaluation.Budget"/>).
    /// </para>
    /// </remarks>
    public sealed class FlowExpression
    {
        /// <summary>
        /// Gets the text the expression was read from.
        /// </summary>
        public string Text { get; }

        /// <summary>
        /// Gets the root of the syntax tree.
        /// </summary>
        internal FlowNode Root { get; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="root">The syntax tree.</param>
        private FlowExpression(string text, FlowNode root)
        {
            Text = text;
            Root = root;
        }

        /// <summary>
        /// Reads an expression.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <returns>The expression.</returns>
        /// <exception cref="FlowSyntaxException">The text is no expression.</exception>
        public static FlowExpression Parse(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                throw new FlowSyntaxException("the expression is empty.");
            }

            var parser = new Parser(Tokenize(text));
            var root = parser.ParseExpression();

            parser.ExpectEnd();

            return new FlowExpression(text, root);
        }

        /// <summary>
        /// Evaluates the expression.
        /// </summary>
        /// <param name="evaluation">The values the expression may read.</param>
        /// <returns>The value.</returns>
        public object Evaluate(FlowEvaluation evaluation)
        {
            return Root.Evaluate(evaluation);
        }

        /// <summary>
        /// Lists the problems the expression has before it runs: unknown names, unknown
        /// functions, a wrong number of arguments, fields the class does not have.
        /// </summary>
        /// <param name="check">What is known when the rule is saved.</param>
        /// <returns>The problems; empty when none is found.</returns>
        public IReadOnlyList<string> Check(FlowCheck check)
        {
            var problems = new List<string>();

            Root.Check(check, problems);

            return problems;
        }

        /// <summary>
        /// Returns the expression's text.
        /// </summary>
        /// <returns>The text.</returns>
        public override string ToString()
        {
            return Text;
        }

        /// <summary>
        /// Splits a text into tokens.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <returns>The tokens, ended by an end token.</returns>
        private static List<Token> Tokenize(string text)
        {
            var tokens = new List<Token>();
            var i = 0;

            while (i < text.Length)
            {
                var c = text[i];

                if (char.IsWhiteSpace(c))
                {
                    i++;
                    continue;
                }

                if (char.IsDigit(c))
                {
                    var start = i;

                    while (i < text.Length && (char.IsDigit(text[i]) || (text[i] == '.' && i + 1 < text.Length && char.IsDigit(text[i + 1]))))
                    {
                        i++;
                    }

                    tokens.Add(new Token(TokenKind.Number, text[start..i], start));
                    continue;
                }

                if (char.IsLetter(c) || c == '_')
                {
                    var start = i;

                    while (i < text.Length && (char.IsLetterOrDigit(text[i]) || text[i] == '_'))
                    {
                        i++;
                    }

                    tokens.Add(new Token(TokenKind.Name, text[start..i], start));
                    continue;
                }

                if (c is '"' or '\'')
                {
                    var start = i;
                    var builder = new StringBuilder();

                    i++;

                    while (i < text.Length && text[i] != c)
                    {
                        if (text[i] == '\\' && i + 1 < text.Length)
                        {
                            i++;
                            builder.Append(text[i] switch { 'n' => '\n', 't' => '\t', _ => text[i] });
                        }
                        else
                        {
                            builder.Append(text[i]);
                        }

                        i++;
                    }

                    if (i >= text.Length)
                    {
                        throw new FlowSyntaxException($"the text starting at position {start + 1} is not closed.");
                    }

                    i++;
                    tokens.Add(new Token(TokenKind.String, builder.ToString(), start));
                    continue;
                }

                var two = i + 1 < text.Length ? text.Substring(i, 2) : null;

                if (two is "==" or "!=" or "<>" or "<=" or ">=" or "??" or "&&" or "||")
                {
                    tokens.Add(new Token(TokenKind.Symbol, two switch { "&&" => "and", "||" => "or", _ => two }, i));
                    i += 2;
                    continue;
                }

                if ("+-*/%()[].,=<>!".Contains(c))
                {
                    tokens.Add(new Token(TokenKind.Symbol, c.ToString(), i));
                    i++;
                    continue;
                }

                throw new FlowSyntaxException($"unexpected '{c}' at position {i + 1}.");
            }

            tokens.Add(new Token(TokenKind.End, string.Empty, text.Length));

            return tokens;
        }

        /// <summary>
        /// The kind of a token.
        /// </summary>
        private enum TokenKind
        {
            Number,
            String,
            Name,
            Symbol,
            End
        }

        /// <summary>
        /// A token.
        /// </summary>
        /// <param name="Kind">The kind.</param>
        /// <param name="Text">The text, unquoted for a string.</param>
        /// <param name="Position">The position in the expression.</param>
        private sealed record Token(TokenKind Kind, string Text, int Position)
        {
            /// <summary>
            /// Determines whether the token is a symbol or a keyword.
            /// </summary>
            /// <param name="text">The symbol or keyword.</param>
            /// <returns><see langword="true"/> when it is.</returns>
            public bool Is(string text)
            {
                return (Kind == TokenKind.Symbol && Text == text)
                    || (Kind == TokenKind.Name && string.Equals(Text, text, StringComparison.OrdinalIgnoreCase) && Keywords.Contains(text));
            }
        }

        /// <summary>
        /// The words that are not names.
        /// </summary>
        private static readonly HashSet<string> Keywords = new(StringComparer.OrdinalIgnoreCase) { "and", "or", "not", "true", "false", "null" };

        /// <summary>
        /// A recursive descent parser over the tokens.
        /// </summary>
        /// <param name="tokens">The tokens.</param>
        private sealed class Parser(List<Token> tokens)
        {
            private int _position;

            private Token Current => tokens[_position];

            private Token Next()
            {
                return tokens[_position++];
            }

            private bool Accept(string symbol)
            {
                if (Current.Is(symbol))
                {
                    _position++;
                    return true;
                }

                return false;
            }

            private void Expect(string symbol)
            {
                if (!Accept(symbol))
                {
                    throw new FlowSyntaxException($"'{symbol}' expected at position {Current.Position + 1}{Found()}.");
                }
            }

            private string Found()
            {
                return Current.Kind == TokenKind.End ? ", the expression ends" : $", found '{Current.Text}'";
            }

            public void ExpectEnd()
            {
                if (Current.Kind != TokenKind.End)
                {
                    throw new FlowSyntaxException($"unexpected '{Current.Text}' at position {Current.Position + 1}.");
                }
            }

            public FlowNode ParseExpression()
            {
                var left = ParseOr();

                while (Accept("??"))
                {
                    left = new BinaryNode("??", left, ParseOr());
                }

                return left;
            }

            private FlowNode ParseOr()
            {
                var left = ParseAnd();

                while (Accept("or"))
                {
                    left = new BinaryNode("or", left, ParseAnd());
                }

                return left;
            }

            private FlowNode ParseAnd()
            {
                var left = ParseNot();

                while (Accept("and"))
                {
                    left = new BinaryNode("and", left, ParseNot());
                }

                return left;
            }

            private FlowNode ParseNot()
            {
                if (Accept("not") || Accept("!"))
                {
                    return new UnaryNode("not", ParseNot());
                }

                return ParseComparison();
            }

            private FlowNode ParseComparison()
            {
                var left = ParseAdditive();

                foreach (var op in new[] { "==", "!=", "<>", "<=", ">=", "=", "<", ">" })
                {
                    if (Accept(op))
                    {
                        var normalized = op switch { "==" => "=", "<>" => "!=", _ => op };

                        return new BinaryNode(normalized, left, ParseAdditive());
                    }
                }

                return left;
            }

            private FlowNode ParseAdditive()
            {
                var left = ParseMultiplicative();

                while (true)
                {
                    if (Accept("+"))
                    {
                        left = new BinaryNode("+", left, ParseMultiplicative());
                    }
                    else if (Accept("-"))
                    {
                        left = new BinaryNode("-", left, ParseMultiplicative());
                    }
                    else
                    {
                        return left;
                    }
                }
            }

            private FlowNode ParseMultiplicative()
            {
                var left = ParseUnary();

                while (true)
                {
                    if (Accept("*"))
                    {
                        left = new BinaryNode("*", left, ParseUnary());
                    }
                    else if (Accept("/"))
                    {
                        left = new BinaryNode("/", left, ParseUnary());
                    }
                    else if (Accept("%"))
                    {
                        left = new BinaryNode("%", left, ParseUnary());
                    }
                    else
                    {
                        return left;
                    }
                }
            }

            private FlowNode ParseUnary()
            {
                if (Accept("-"))
                {
                    return new UnaryNode("-", ParseUnary());
                }

                return ParsePostfix(ParsePrimary());
            }

            private FlowNode ParsePostfix(FlowNode node)
            {
                while (true)
                {
                    if (Accept("."))
                    {
                        if (Current.Kind != TokenKind.Name)
                        {
                            throw new FlowSyntaxException($"a name expected after '.' at position {Current.Position + 1}{Found()}.");
                        }

                        var name = Next().Text;

                        node = Accept("(")
                            ? new CallNode(name, [node, .. ParseArguments()], method: true)
                            : new MemberNode(node, name);
                    }
                    else if (Accept("["))
                    {
                        var index = ParseExpression();

                        Expect("]");
                        node = new IndexNode(node, index);
                    }
                    else
                    {
                        return node;
                    }
                }
            }

            private List<FlowNode> ParseArguments()
            {
                var arguments = new List<FlowNode>();

                if (Accept(")"))
                {
                    return arguments;
                }

                do
                {
                    arguments.Add(ParseExpression());
                }
                while (Accept(","));

                Expect(")");

                return arguments;
            }

            private FlowNode ParsePrimary()
            {
                var token = Current;

                switch (token.Kind)
                {
                    case TokenKind.Number:
                        Next();
                        // "1.2.3" or a number beyond the range is a fault of the text, told like any other
                        return decimal.TryParse(token.Text, NumberStyles.Number, CultureInfo.InvariantCulture, out var number)
                            ? new LiteralNode(number)
                            : throw new FlowSyntaxException($"'{token.Text}' at position {token.Position + 1} is no number.");

                    case TokenKind.String:
                        Next();
                        return new LiteralNode(token.Text);

                    case TokenKind.Name when token.Is("true"):
                        Next();
                        return new LiteralNode(true);

                    case TokenKind.Name when token.Is("false"):
                        Next();
                        return new LiteralNode(false);

                    case TokenKind.Name when token.Is("null"):
                        Next();
                        return new LiteralNode(null);

                    case TokenKind.Name when !Keywords.Contains(token.Text):
                        Next();
                        return Accept("(")
                            ? new CallNode(token.Text, ParseArguments(), method: false)
                            : new NameNode(token.Text);
                }

                if (Accept("("))
                {
                    var inner = ParseExpression();

                    Expect(")");

                    return inner;
                }

                throw new FlowSyntaxException($"a value expected at position {token.Position + 1}{Found()}.");
            }
        }
    }

    /// <summary>
    /// The text of an expression is no expression.
    /// </summary>
    /// <param name="message">What is wrong.</param>
    public sealed class FlowSyntaxException(string message) : Exception(message)
    {
    }

    /// <summary>
    /// A node of an expression's syntax tree.
    /// </summary>
    internal abstract class FlowNode
    {
        /// <summary>
        /// Evaluates the node.
        /// </summary>
        /// <param name="evaluation">The values the node may read.</param>
        /// <returns>The value.</returns>
        public object Evaluate(FlowEvaluation evaluation)
        {
            evaluation.Spend();

            return Compute(evaluation);
        }

        /// <summary>
        /// Computes the node's value.
        /// </summary>
        /// <param name="evaluation">The values the node may read.</param>
        /// <returns>The value.</returns>
        protected abstract object Compute(FlowEvaluation evaluation);

        /// <summary>
        /// Adds the problems of the node and its children.
        /// </summary>
        /// <param name="check">What is known when the rule is saved.</param>
        /// <param name="problems">The problems found so far.</param>
        public abstract void Check(FlowCheck check, List<string> problems);
    }

    /// <summary>
    /// A literal value.
    /// </summary>
    /// <param name="value">The value.</param>
    internal sealed class LiteralNode(object value) : FlowNode
    {
        /// <summary>
        /// Gets the value; the rule editor reads a condition as rules through it.
        /// </summary>
        public object Value => value;

        /// <summary>
        /// Computes the node's value.
        /// </summary>
        /// <param name="evaluation">The values the node may read.</param>
        /// <returns>The literal.</returns>
        protected override object Compute(FlowEvaluation evaluation) => value;

        /// <summary>
        /// A literal has no problems.
        /// </summary>
        /// <param name="check">What is known when the rule is saved.</param>
        /// <param name="problems">The problems found so far.</param>
        public override void Check(FlowCheck check, List<string> problems)
        {
        }
    }

    /// <summary>
    /// A name: a variable, a root of the flow (<c>object</c>, <c>trigger</c>, …) or a function
    /// without arguments (<c>now</c>).
    /// </summary>
    /// <param name="name">The name.</param>
    internal sealed class NameNode(string name) : FlowNode
    {
        /// <summary>
        /// Gets the name.
        /// </summary>
        public string Name => name;

        /// <summary>
        /// Computes the node's value.
        /// </summary>
        /// <param name="evaluation">The values the node may read.</param>
        /// <returns>The value bound to the name.</returns>
        protected override object Compute(FlowEvaluation evaluation)
        {
            if (evaluation.TryResolve(name, out var value))
            {
                return value;
            }

            if (FlowFunctions.Find(name, 0) is { } function)
            {
                return function.Invoke([], evaluation);
            }

            throw new InvalidOperationException($"Unknown name '{name}'.");
        }

        /// <summary>
        /// Reports a name that is neither a root, a variable nor a function.
        /// </summary>
        /// <param name="check">What is known when the rule is saved.</param>
        /// <param name="problems">The problems found so far.</param>
        public override void Check(FlowCheck check, List<string> problems)
        {
            if (!check.Knows(name) && FlowFunctions.Find(name, 0) is null)
            {
                problems.Add($"unknown name '{name}'.");
            }
        }
    }

    /// <summary>
    /// A member of a value: <c>object.summary</c>, <c>object.Impact</c>, <c>list.size</c>.
    /// </summary>
    /// <param name="target">The value whose member is read.</param>
    /// <param name="name">The member.</param>
    internal sealed class MemberNode(FlowNode target, string name) : FlowNode
    {
        /// <summary>
        /// Gets what the member is read from; the rule editor reads a condition as rules through it.
        /// </summary>
        public FlowNode Target => target;

        /// <summary>
        /// Gets the name of the member; the rule editor reads a condition as rules through it.
        /// </summary>
        public string Member => name;

        /// <summary>
        /// Computes the node's value.
        /// </summary>
        /// <param name="evaluation">The values the node may read.</param>
        /// <returns>The member's value.</returns>
        protected override object Compute(FlowEvaluation evaluation)
        {
            var value = target.Evaluate(evaluation);

            // a member that is no property of the value but a function of one argument is that
            // function: object.summary.upper, siblings.size
            if (!FlowValues.HasMember(value, name) && FlowFunctions.Find(name, 1) is { } function)
            {
                return function.Invoke([value], evaluation);
            }

            return FlowValues.Member(value, name, evaluation);
        }

        /// <summary>
        /// Checks the target and, for a member of the rule's object, that the class has it.
        /// </summary>
        /// <param name="check">What is known when the rule is saved.</param>
        /// <param name="problems">The problems found so far.</param>
        public override void Check(FlowCheck check, List<string> problems)
        {
            target.Check(check, problems);

            if (target is NameNode source)
            {
                check.Member?.Invoke(source.Name, name);
            }

            if (target is NameNode root
                && string.Equals(root.Name, "object", StringComparison.OrdinalIgnoreCase)
                && !check.IsVariable(root.Name)
                && !FlowValues.ObjectMembers.Contains(name)
                && FlowFunctions.Find(name, 1) is null
                && check.FieldNames is { } fields
                && !fields.Contains(name))
            {
                problems.Add($"the class has no field '{name}'.");
            }
        }
    }

    /// <summary>
    /// An index into a value: <c>changes["Priority"]</c>, <c>list[0]</c>.
    /// </summary>
    /// <param name="target">The value indexed.</param>
    /// <param name="index">The index.</param>
    internal sealed class IndexNode(FlowNode target, FlowNode index) : FlowNode
    {
        /// <summary>
        /// Computes the node's value.
        /// </summary>
        /// <param name="evaluation">The values the node may read.</param>
        /// <returns>The value at the index.</returns>
        protected override object Compute(FlowEvaluation evaluation)
        {
            var value = target.Evaluate(evaluation);
            var key = index.Evaluate(evaluation);

            if (value is IReadOnlyList<object> list && FlowValues.ToNumber(key) is decimal number)
            {
                var position = (int)number;

                if (position < 0)
                {
                    position += list.Count;
                }

                return position >= 0 && position < list.Count ? list[position] : null;
            }

            return FlowValues.Member(value, FlowValues.ToText(key), evaluation);
        }

        /// <summary>
        /// Checks the target and the index.
        /// </summary>
        /// <param name="check">What is known when the rule is saved.</param>
        /// <param name="problems">The problems found so far.</param>
        public override void Check(FlowCheck check, List<string> problems)
        {
            target.Check(check, problems);
            index.Check(check, problems);

            if (target is NameNode source && index is LiteralNode { Value: string member })
            {
                check.Member?.Invoke(source.Name, member);
            }
        }
    }

    /// <summary>
    /// A call of a function: <c>upper(x)</c>, or as a method <c>x.upper()</c>.
    /// </summary>
    /// <param name="name">The function.</param>
    /// <param name="arguments">The arguments, the target of a method first.</param>
    /// <param name="method">Whether the call was written as a method.</param>
    internal sealed class CallNode(string name, List<FlowNode> arguments, bool method) : FlowNode
    {
        /// <summary>
        /// Gets the name of the function; the rule editor reads a condition as rules through it.
        /// </summary>
        public string Function => name;

        /// <summary>
        /// Gets the arguments, the receiver of a method call first; the rule editor reads a condition as rules through it.
        /// </summary>
        public IReadOnlyList<FlowNode> Arguments => arguments;

        /// <summary>
        /// Computes the node's value.
        /// </summary>
        /// <param name="evaluation">The values the node may read.</param>
        /// <returns>The function's result.</returns>
        protected override object Compute(FlowEvaluation evaluation)
        {
            var function = FlowFunctions.Find(name, arguments.Count)
                ?? throw new InvalidOperationException($"Unknown function '{name}' with {arguments.Count} arguments.");

            return function.Invoke([.. arguments.Select(x => x.Evaluate(evaluation))], evaluation);
        }

        /// <summary>
        /// Checks that the function exists for the number of arguments, and the arguments.
        /// </summary>
        /// <param name="check">What is known when the rule is saved.</param>
        /// <param name="problems">The problems found so far.</param>
        public override void Check(FlowCheck check, List<string> problems)
        {
            if (FlowFunctions.Find(name, arguments.Count) is null)
            {
                problems.Add(FlowFunctions.Exists(name)
                    ? $"the function '{name}' does not take {(method ? arguments.Count - 1 : arguments.Count)} arguments{(method ? " after its value" : string.Empty)}."
                    : $"unknown function '{name}'.");
            }

            foreach (var argument in arguments)
            {
                argument.Check(check, problems);
            }
        }
    }

    /// <summary>
    /// An operator with one operand.
    /// </summary>
    /// <param name="op">The operator: <c>not</c> or <c>-</c>.</param>
    /// <param name="operand">The operand.</param>
    internal sealed class UnaryNode(string op, FlowNode operand) : FlowNode
    {
        /// <summary>
        /// Gets the operator; the rule editor reads a condition as rules through it.
        /// </summary>
        public string Operator => op;

        /// <summary>
        /// Gets the operand; the rule editor reads a condition as rules through it.
        /// </summary>
        public FlowNode Operand => operand;

        /// <summary>
        /// Computes the node's value.
        /// </summary>
        /// <param name="evaluation">The values the node may read.</param>
        /// <returns>The value.</returns>
        protected override object Compute(FlowEvaluation evaluation)
        {
            var value = operand.Evaluate(evaluation);

            return op == "not"
                ? !FlowValues.IsTrue(value)
                : -(FlowValues.ToNumber(value) ?? throw new InvalidOperationException($"'{FlowValues.ToText(value)}' is no number."));
        }

        /// <summary>
        /// Checks the operand.
        /// </summary>
        /// <param name="check">What is known when the rule is saved.</param>
        /// <param name="problems">The problems found so far.</param>
        public override void Check(FlowCheck check, List<string> problems)
        {
            operand.Check(check, problems);
        }
    }

    /// <summary>
    /// An operator with two operands.
    /// </summary>
    /// <param name="op">The operator.</param>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    internal sealed class BinaryNode(string op, FlowNode left, FlowNode right) : FlowNode
    {
        /// <summary>
        /// Gets the operator, normalized (<c>=</c>, <c>!=</c>); the rule editor reads a condition as rules through it.
        /// </summary>
        public string Operator => op;

        /// <summary>
        /// Gets the left operand; the rule editor reads a condition as rules through it.
        /// </summary>
        public FlowNode Left => left;

        /// <summary>
        /// Gets the right operand; the rule editor reads a condition as rules through it.
        /// </summary>
        public FlowNode Right => right;

        /// <summary>
        /// Computes the node's value; <c>and</c>, <c>or</c> and <c>??</c> evaluate their right
        /// operand only when it decides.
        /// </summary>
        /// <param name="evaluation">The values the node may read.</param>
        /// <returns>The value.</returns>
        protected override object Compute(FlowEvaluation evaluation)
        {
            switch (op)
            {
                case "and":
                    return FlowValues.IsTrue(left.Evaluate(evaluation)) && FlowValues.IsTrue(right.Evaluate(evaluation));

                case "or":
                    return FlowValues.IsTrue(left.Evaluate(evaluation)) || FlowValues.IsTrue(right.Evaluate(evaluation));

                case "??":
                    var first = left.Evaluate(evaluation);

                    return FlowValues.IsEmpty(first) ? right.Evaluate(evaluation) : first;
            }

            var a = left.Evaluate(evaluation);
            var b = right.Evaluate(evaluation);

            return op switch
            {
                "=" => FlowValues.AreEqual(a, b),
                "!=" => !FlowValues.AreEqual(a, b),
                "<" => FlowValues.Compare(a, b) < 0,
                "<=" => FlowValues.Compare(a, b) <= 0,
                ">" => FlowValues.Compare(a, b) > 0,
                ">=" => FlowValues.Compare(a, b) >= 0,
                "+" => Add(a, b),
                _ => Arithmetic(a, b)
            };
        }

        /// <summary>
        /// Adds two numbers, or joins two texts when either is none.
        /// </summary>
        /// <param name="a">The left value.</param>
        /// <param name="b">The right value.</param>
        /// <returns>The sum or the joined text.</returns>
        private static object Add(object a, object b)
        {
            if (a is decimal or int or long or double && FlowValues.ToNumber(b) is decimal y && FlowValues.ToNumber(a) is decimal x)
            {
                return x + y;
            }

            return FlowValues.ToText(a) + FlowValues.ToText(b);
        }

        /// <summary>
        /// Computes <c>- * / %</c>.
        /// </summary>
        /// <param name="a">The left value.</param>
        /// <param name="b">The right value.</param>
        /// <returns>The result.</returns>
        private object Arithmetic(object a, object b)
        {
            var x = FlowValues.ToNumber(a) ?? throw new InvalidOperationException($"'{FlowValues.ToText(a)}' is no number.");
            var y = FlowValues.ToNumber(b) ?? throw new InvalidOperationException($"'{FlowValues.ToText(b)}' is no number.");

            if (op is "/" or "%" && y == 0)
            {
                throw new InvalidOperationException("Division by zero.");
            }

            return op switch
            {
                "-" => x - y,
                "*" => x * y,
                "/" => x / y,
                _ => x % y
            };
        }

        /// <summary>
        /// Checks both operands.
        /// </summary>
        /// <param name="check">What is known when the rule is saved.</param>
        /// <param name="problems">The problems found so far.</param>
        public override void Check(FlowCheck check, List<string> problems)
        {
            left.Check(check, problems);
            right.Check(check, problems);
        }
    }

    /// <summary>
    /// What is known about a flow when it is saved: the names it may use and the fields of the
    /// rule's class.
    /// </summary>
    public sealed class FlowCheck
    {
        private readonly HashSet<string> _variables = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Gets what is told every member an expression reads from a name (<c>row.city</c>,
        /// <c>row["city"]</c>), so a caller can see which values the expression depends on.
        /// </summary>
        public Action<string, string> Member { get; init; }

        /// <summary>
        /// Gets the names every expression of the caller knows, besides its variables.
        /// </summary>
        public IReadOnlySet<string> Roots { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Gets the names of the fields of the rule's class, or <see langword="null"/> when the rule
        /// covers every class and an <c>object.X</c> cannot be checked.
        /// </summary>
        public IReadOnlySet<string> FieldNames { get; init; }

        /// <summary>
        /// Gets the variables declared so far, to be restored after a branch.
        /// </summary>
        public IReadOnlyCollection<string> Variables => [.. _variables];

        /// <summary>
        /// Replaces the declared variables, as a branch of a decision starts and ends.
        /// </summary>
        /// <param name="variables">The names.</param>
        public void Restore(IEnumerable<string> variables)
        {
            _variables.Clear();
            _variables.UnionWith(variables);
        }

        /// <summary>
        /// Declares a variable, from its statement on.
        /// </summary>
        /// <param name="name">The name.</param>
        public void Declare(string name)
        {
            _variables.Add(name);
        }

        /// <summary>
        /// Determines whether a name is a variable of the flow.
        /// </summary>
        /// <param name="name">The name.</param>
        /// <returns><see langword="true"/> when it is.</returns>
        public bool IsVariable(string name)
        {
            return _variables.Contains(name);
        }

        /// <summary>
        /// Determines whether a name is known: a root or a variable.
        /// </summary>
        /// <param name="name">The name.</param>
        /// <returns><see langword="true"/> when it is.</returns>
        public bool Knows(string name)
        {
            return Roots.Contains(name) || _variables.Contains(name);
        }
    }
}
