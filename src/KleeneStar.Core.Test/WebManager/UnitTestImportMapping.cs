using KleeneStar.Core.WebDataImport;
using KleeneStar.Core.WebExpression;

namespace KleeneStar.Core.Test.WebManager
{
    /// <summary>
    /// Tests the mapping of an import.
    /// </summary>
    public class UnitTestImportMapping
    {
        private static readonly string[] _columns = ["id", "name", "kind", "Serial no"];

        private static Dictionary<string, string> Row(string name, string kind, string serial = "S1")
        {
            return new Dictionary<string, string> { ["id"] = "1", ["name"] = name, ["kind"] = kind, ["Serial no"] = serial };
        }

        /// <summary>
        /// Tests that the former object of target and column is one assignment per entry.
        /// </summary>
        [Fact]
        public void FormerMappingIsRead()
        {
            var mapping = ImportMapping.Parse("""{ "summary": "name", "description": "kind" }""");
            var result = mapping.Apply(Row(" Laptop ", ""), _columns);

            Assert.Empty(mapping.Problems);
            Assert.Equal("Laptop", result.Values["summary"]);
            Assert.Equal(string.Empty, result.Values["description"]);
        }

        /// <summary>
        /// Tests composing, translating, deciding, remembering and leaving rows out.
        /// </summary>
        [Fact]
        public void BlocksFillByRow()
        {
            var mapping = ImportMapping.Parse
            (
                """
                [
                  { "type": "if", "branches": [
                    { "key": "if", "fields": { "condition": { "mode": "rules", "match": "all", "rules": [ { "left": "row.kind", "op": "eq", "right": "junk" } ] } },
                      "blocks": [ { "type": "skip", "fields": { "message": "junk {{row.id}}" } } ] } ] },
                  { "type": "let", "fields": { "variable": "label", "expression": "upper(row.name)" } },
                  { "type": "compose", "fields": { "target": "summary", "value": "{{label}} ({{row[\"Serial no\"]}})" } },
                  { "type": "translate", "fields": { "target": "description", "column": "kind", "table": "hw = Hardware", "other": "reject" } }
                ]
                """
            );

            Assert.Empty(mapping.Problems);
            Assert.Contains("Serial no", mapping.Columns);
            Assert.Contains("kind", mapping.Columns);

            var result = mapping.Apply(Row("laptop", "HW"), _columns);

            Assert.Equal("LAPTOP (S1)", result.Values["summary"]);
            Assert.Equal("Hardware", result.Values["description"]);

            var skipped = mapping.Apply(Row("x", "junk"), _columns);

            Assert.True(skipped.Skipped);
            Assert.Equal("junk 1", skipped.Message);
            Assert.Throws<ImportException>(() => mapping.Apply(Row("x", "other"), _columns));
        }

        /// <summary>
        /// Tests that an incomplete block and an unreadable expression are told by their step.
        /// </summary>
        [Fact]
        public void ProblemsNameTheStep()
        {
            var mapping = ImportMapping.Parse
            (
                """[ { "type": "assign", "fields": { "target": "summary" } }, { "type": "compose", "fields": { "target": "summary", "value": "{{ nobody }}" } } ]"""
            );

            Assert.Equal(["1", "2"], mapping.Problems.Select(x => x.Arguments[0]));
        }

        /// <summary>
        /// Tests that a column is named by an expression, whatever it is called.
        /// </summary>
        [Theory]
        [InlineData("name")]
        [InlineData("Serial no")]
        [InlineData("say \"hi\"")]
        public void ColumnPathsParse(string column)
        {
            var cells = new FlowMap { [column] = "value" };
            var expression = FlowExpression.Parse(ImportMapping.Path(column));

            Assert.Equal("value", FlowValues.ToText(expression.Evaluate(new FlowEvaluation(name => (name == "row", cells)))));
        }

        /// <summary>
        /// Tests that a column named by a computed name, which the source no longer has, refuses
        /// the row instead of reading as blank.
        /// </summary>
        [Theory]
        [InlineData("""{{row[\"go\" + \"ne\"]}}""")]
        [InlineData("""{{field(row, \"gone\")}}""")]
        public void ComputedColumnMustExist(string value)
        {
            var mapping = ImportMapping.Parse($$"""[ { "type": "compose", "fields": { "target": "summary", "value": "{{value}}" } } ]""");

            Assert.Empty(mapping.Problems);
            Assert.Throws<ImportException>(() => mapping.Apply(Row("x", "y"), _columns));
        }

        /// <summary>
        /// Tests that a long cell is taken whole, and that an expression refuses it rather than
        /// cutting it.
        /// </summary>
        [Fact]
        public void LongTextIsNeverCut()
        {
            var text = new string('a', FlowValues.MaxText + 10);
            var assigned = ImportMapping.Parse("""{ "description": "name" }""");
            var composed = ImportMapping.Parse("""[ { "type": "compose", "fields": { "target": "description", "value": "{{row.name}}" } } ]""");
            var joined = ImportMapping.Parse("""[ { "type": "compose", "fields": { "target": "description", "value": "{{row.name}}{{row.name}}" } } ]""");

            Assert.Equal(text, assigned.Apply(Row(text, "y"), _columns).Values["description"]);
            Assert.Throws<ImportException>(() => composed.Apply(Row(text, "y"), _columns));
            Assert.Throws<ImportException>(() => joined.Apply(Row(new string('a', 40_000), "y"), _columns));
        }

        /// <summary>
        /// Tests that a variable is known after a decision only when every way through it
        /// remembers it.
        /// </summary>
        [Theory]
        [InlineData(false, false, 1)]
        [InlineData(true, false, 1)]
        [InlineData(true, true, 0)]
        public void VariablesBelongToTheirBranch(bool otherwise, bool declared, int problems)
        {
            const string let = """{ "type": "let", "fields": { "variable": "x", "expression": "1" } }""";
            var other = otherwise ? $$""", { "key": "else", "blocks": [ {{(declared ? let : string.Empty)}} ] }""" : string.Empty;
            var mapping = ImportMapping.Parse($$"""
                [ { "type": "if", "branches": [ { "key": "if", "fields": {}, "blocks": [ {{let}} ] }{{other}} ] },
                  { "type": "compose", "fields": { "target": "summary", "value": "{{"{{x}}"}}" } } ]
                """);

            Assert.Equal(problems, mapping.Problems.Count);
        }

        /// <summary>
        /// Tests that a number that is none is told as a syntax error.
        /// </summary>
        [Theory]
        [InlineData("1.2.3")]
        [InlineData("99999999999999999999999999999999")]
        public void UnreadableNumberIsASyntaxError(string number)
        {
            Assert.Throws<FlowSyntaxException>(() => FlowExpression.Parse(number));
        }
    }
}
