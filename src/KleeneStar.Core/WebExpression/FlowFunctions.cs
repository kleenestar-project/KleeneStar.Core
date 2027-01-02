using KleeneStar.Core;
using KleeneStar.Core.WebQuickfilter;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebExpression
{
    /// <summary>
    /// A function of the flow language.
    /// </summary>
    /// <param name="Name">The name.</param>
    /// <param name="Min">The fewest arguments.</param>
    /// <param name="Max">The most arguments.</param>
    /// <param name="Body">Computes the result.</param>
    public sealed record FlowFunction(string Name, int Min, int Max, Func<object[], FlowEvaluation, object> Body)
    {
        /// <summary>
        /// Calls the function.
        /// </summary>
        /// <param name="arguments">The arguments.</param>
        /// <param name="evaluation">The evaluation.</param>
        /// <returns>The result.</returns>
        public object Invoke(object[] arguments, FlowEvaluation evaluation)
        {
            return Body(arguments, evaluation);
        }
    }

    /// <summary>
    /// The functions of the flow language: texts, lists, numbers, dates and objects, and what the
    /// plugins add (<see cref="IFlowFunction"/>).
    /// </summary>
    /// <remarks>
    /// Every function is pure: it reads its arguments and the objects they name and writes
    /// nothing, so an expression can be evaluated as often as a resumed job needs. A function
    /// over a list visits each item, which the evaluation's budget counts.
    /// </remarks>
    public static class FlowFunctions
    {
        /// <summary>
        /// How long a regular expression may take.
        /// </summary>
        private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(200);

        /// <summary>
        /// The functions by name.
        /// </summary>
        private static readonly Dictionary<string, FlowFunction> _functions = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Initializes the function table.
        /// </summary>
        static FlowFunctions()
        {
            // texts
            Add("upper", 1, 1, a => Text(a[0]).ToUpperInvariant());
            Add("lower", 1, 1, a => Text(a[0]).ToLowerInvariant());
            Add("trim", 1, 1, a => Text(a[0]).Trim());
            Add("length", 1, 1, a => (decimal)(a[0] is IReadOnlyList<object> l ? l.Count : Text(a[0]).Length));
            Add("left", 2, 2, a => { var t = Text(a[0]); var n = Math.Clamp(Int(a[1]), 0, t.Length); return t[..n]; });
            Add("right", 2, 2, a => { var t = Text(a[0]); var n = Math.Clamp(Int(a[1]), 0, t.Length); return t[^n..]; });
            Add("replace", 3, 3, a => Text(a[0]).Replace(Text(a[1]), Text(a[2]), StringComparison.OrdinalIgnoreCase));
            Add("startsWith", 2, 2, a => Text(a[0]).StartsWith(Text(a[1]), StringComparison.OrdinalIgnoreCase));
            Add("endsWith", 2, 2, a => Text(a[0]).EndsWith(Text(a[1]), StringComparison.OrdinalIgnoreCase));
            Add("contains", 2, 2, a => a[0] is IReadOnlyList<object> list
                ? list.Any(x => FlowValues.AreEqual(x, a[1]))
                : Text(a[0]).Contains(Text(a[1]), StringComparison.OrdinalIgnoreCase));
            Add("regex", 2, 2, a => Regex.IsMatch(Text(a[0]), Text(a[1]), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout));
            Add("split", 2, 2, a => Text(a[0]).Split(Text(a[1]), StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Cast<object>().ToList());
            Add("text", 1, 1, a => Text(a[0]));
            Add("concat", 1, 8, a => string.Concat(a.Select(Text)));

            // lists
            Add("size", 1, 1, a => (decimal)FlowValues.ToList(a[0]).Count);
            Add("count", 1, 1, a => (decimal)FlowValues.ToList(a[0]).Count);
            Add("first", 1, 1, a => FlowValues.ToList(a[0]).FirstOrDefault());
            Add("last", 1, 1, a => FlowValues.ToList(a[0]).LastOrDefault());
            Add("join", 1, 2, a => string.Join(a.Length > 1 ? Text(a[1]) : ", ", FlowValues.ToList(a[0]).Select(Text).Where(x => x.Length > 0)));
            Add("distinct", 1, 1, a => Distinct(FlowValues.ToList(a[0])));
            Add("sum", 1, 1, a => FlowValues.ToList(a[0]).Select(FlowValues.ToNumber).Sum(x => x ?? 0));
            Add("min", 1, 2, a => a.Length == 2 ? Pick(a[0], a[1], -1) : FlowValues.ToList(a[0]).Where(x => !FlowValues.IsEmpty(x)).Aggregate((object)null, (m, x) => m is null || FlowValues.Compare(x, m) < 0 ? x : m));
            Add("max", 1, 2, a => a.Length == 2 ? Pick(a[0], a[1], 1) : FlowValues.ToList(a[0]).Where(x => !FlowValues.IsEmpty(x)).Aggregate((object)null, (m, x) => m is null || FlowValues.Compare(x, m) > 0 ? x : m));
            Add("isEmpty", 1, 1, a => FlowValues.IsEmpty(a[0]));
            Add("isNotEmpty", 1, 1, a => !FlowValues.IsEmpty(a[0]));
            Add("list", 0, 8, a => a.ToList());

            // logic and numbers
            Add("iif", 3, 3, a => FlowValues.IsTrue(a[0]) ? a[1] : a[2]);
            Add("coalesce", 1, 8, a => a.FirstOrDefault(x => !FlowValues.IsEmpty(x)));
            Add("number", 1, 1, a => FlowValues.ToNumber(a[0]));
            Add("round", 1, 2, a => Number(a[0]) is decimal d ? Math.Round(d, a.Length > 1 ? Math.Clamp(Int(a[1]), 0, 12) : 0, MidpointRounding.AwayFromZero) : null);
            Add("floor", 1, 1, a => Number(a[0]) is decimal d ? Math.Floor(d) : null);
            Add("ceil", 1, 1, a => Number(a[0]) is decimal d ? Math.Ceiling(d) : null);
            Add("abs", 1, 1, a => Number(a[0]) is decimal d ? Math.Abs(d) : null);

            // dates
            Add("now", 0, 0, _ => DateTime.UtcNow);
            Add("today", 0, 0, _ => DateTime.UtcNow.Date);
            Add("date", 1, 1, a => FlowValues.ToDate(a[0]));
            Add("addMinutes", 2, 2, a => Date(a[0])?.AddMinutes((double)(Number(a[1]) ?? 0)));
            Add("addHours", 2, 2, a => Date(a[0])?.AddHours((double)(Number(a[1]) ?? 0)));
            Add("addDays", 2, 2, a => Date(a[0])?.AddDays((double)(Number(a[1]) ?? 0)));
            Add("addMonths", 2, 2, a => Date(a[0])?.AddMonths(Int(a[1])));
            Add("addWorkdays", 2, 2, a => Date(a[0]) is DateTime d ? AddWorkdays(d, Int(a[1])) : null);
            Add("daysBetween", 2, 2, a => Date(a[0]) is DateTime x && Date(a[1]) is DateTime y ? (decimal)Math.Floor((y - x).TotalDays) : null);
            Add("hoursBetween", 2, 2, a => Date(a[0]) is DateTime x && Date(a[1]) is DateTime y ? (decimal)Math.Floor((y - x).TotalHours) : null);
            Add("format", 2, 2, a => Date(a[0]) is DateTime d ? d.ToString(Text(a[1]), CultureInfo.InvariantCulture)
                : Number(a[0]) is decimal n ? n.ToString(Text(a[1]), CultureInfo.InvariantCulture)
                : Text(a[0]));

            // objects
            Add("matches", 1, 2, (a, e) => Matches(a.Length == 2 ? a[0] : Resolve(e, "target"), Text(a[^1])));
            Add("field", 2, 2, (a, e) => FlowValues.Member(a[0], Text(a[1]), e));
        }

        /// <summary>
        /// Returns a function that takes a number of arguments.
        /// </summary>
        /// <param name="name">The name.</param>
        /// <param name="arguments">The number of arguments.</param>
        /// <returns>The function, or <see langword="null"/>.</returns>
        public static FlowFunction Find(string name, int arguments)
        {
            if (name is null)
            {
                return null;
            }

            if (_functions.TryGetValue(name, out var function))
            {
                return arguments >= function.Min && arguments <= function.Max ? function : null;
            }

            // what the plugins add never hides a function of the language
            return CoreHub.FlowFunctionManager.Get(name) is { } added && arguments >= added.Min && arguments <= added.Max
                ? new FlowFunction(added.Name, added.Min, added.Max, added.Invoke)
                : null;
        }

        /// <summary>
        /// Determines whether a function of a name exists, whatever its arguments.
        /// </summary>
        /// <param name="name">The name.</param>
        /// <returns><see langword="true"/> when it does.</returns>
        public static bool Exists(string name)
        {
            return name is not null && (_functions.ContainsKey(name) || CoreHub.FlowFunctionManager.Get(name) is not null);
        }

        /// <summary>
        /// Gets the names of every function, for the help beside the flow.
        /// </summary>
        public static IReadOnlyList<string> Names => [.. _functions.Keys
            .Concat(CoreHub.FlowFunctionManager.Functions.Select(x => x.Name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)];

        /// <summary>
        /// Adds a function that only reads its arguments.
        /// </summary>
        private static void Add(string name, int min, int max, Func<object[], object> body)
        {
            _functions[name] = new FlowFunction(name, min, max, (a, _) => body(a));
        }

        /// <summary>
        /// Adds a function that reads the evaluation as well.
        /// </summary>
        private static void Add(string name, int min, int max, Func<object[], FlowEvaluation, object> body)
        {
            _functions[name] = new FlowFunction(name, min, max, body);
        }

        private static string Text(object value) => FlowValues.ToText(value);

        private static decimal? Number(object value) => FlowValues.ToNumber(value);

        private static DateTime? Date(object value) => FlowValues.ToDate(value);

        private static int Int(object value) => (int)Math.Clamp(FlowValues.ToNumber(value) ?? 0, int.MinValue, int.MaxValue);

        private static object Resolve(FlowEvaluation evaluation, string name) => evaluation.TryResolve(name, out var value) ? value : null;

        /// <summary>
        /// Returns the smaller or the larger of two values.
        /// </summary>
        private static object Pick(object a, object b, int sign)
        {
            return FlowValues.Compare(a, b) * sign >= 0 ? a : b;
        }

        /// <summary>
        /// Removes repeated values, keeping the first.
        /// </summary>
        private static List<object> Distinct(IReadOnlyList<object> list)
        {
            var distinct = new List<object>();

            foreach (var item in list)
            {
                if (!distinct.Any(x => FlowValues.AreEqual(x, item)))
                {
                    distinct.Add(item);
                }
            }

            return distinct;
        }

        /// <summary>
        /// Adds working days, Monday to Friday; a negative count goes back.
        /// </summary>
        private static DateTime AddWorkdays(DateTime date, int days)
        {
            var step = days < 0 ? -1 : 1;
            var remaining = Math.Abs(days);

            while (remaining > 0)
            {
                date = date.AddDays(step);

                if (date.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
                {
                    remaining--;
                }
            }

            return date;
        }

        /// <summary>
        /// Tests an object against a WQL expression; a list matches when every item does.
        /// </summary>
        /// <param name="value">The object or objects.</param>
        /// <param name="wql">The WQL expression.</param>
        /// <returns><see langword="true"/> when it matches.</returns>
        private static bool Matches(object value, string wql)
        {
            var predicate = FlowWql.Compile(wql);
            var objects = FlowValues.ToList(value).OfType<ObjectEntity>().ToList();

            return objects.Count > 0 && objects.All(predicate);
        }
    }

    /// <summary>
    /// The WQL expressions of the flows, compiled once per text unless they hold ids read from
    /// the database.
    /// </summary>
    public static class FlowWql
    {
        /// <summary>
        /// The compiled expressions by text.
        /// </summary>
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Func<ObjectEntity, bool>> _compiled = new(StringComparer.Ordinal);

        /// <summary>
        /// Compiles a WQL expression into a predicate; an expression that does not compile
        /// matches nothing.
        /// </summary>
        /// <param name="wql">The expression.</param>
        /// <returns>The predicate.</returns>
        public static Func<ObjectEntity, bool> Compile(string wql)
        {
            if (string.IsNullOrWhiteSpace(wql))
            {
                return _ => true;
            }

            if (_compiled.Count > 1_000)
            {
                _compiled.Clear();
            }

            if (_compiled.TryGetValue(wql, out var known))
            {
                return known;
            }

            try
            {
                var compiled = WqlFilter.Compile<ObjectEntity>(wql, out var bound)?.Compile() ?? (_ => false);

                // a condition that holds ids read just now (linkedTo, within, a field) is asked
                // anew every time
                return bound ? compiled : _compiled.GetOrAdd(wql, compiled);
            }
            catch (Exception)
            {
                return _ => false;
            }
        }

        /// <summary>
        /// Checks a WQL expression.
        /// </summary>
        /// <param name="wql">The expression.</param>
        /// <returns><see langword="null"/> when it compiles, else the problem.</returns>
        public static string Validate(string wql)
        {
            return WqlFilter.TryValidate<ObjectEntity>(wql, out var error) ? null : $"not valid WQL: {error}";
        }
    }
}
