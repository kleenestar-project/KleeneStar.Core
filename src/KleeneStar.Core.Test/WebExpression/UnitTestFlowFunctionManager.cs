using KleeneStar.Core.Test;
using KleeneStar.Core.WebExpression;

namespace KleeneStar.Core.Test.WebExpression
{
    /// <summary>
    /// Tests the functions plugins add to the flow language.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestFlowFunctionManager
    {
        /// <summary>
        /// A function of a plugin, and one that tries to replace one of the language.
        /// </summary>
        private sealed class Function(string name, object result) : IFlowFunction
        {
            /// <summary>
            /// Gets the name.
            /// </summary>
            public string Name => name;

            /// <summary>
            /// Gets the most arguments.
            /// </summary>
            public int Max => 1;

            /// <summary>
            /// Answers the fixed result.
            /// </summary>
            /// <param name="arguments">The arguments.</param>
            /// <param name="evaluation">The evaluation.</param>
            /// <returns>The result, followed by the arguments.</returns>
            public object Invoke(object[] arguments, FlowEvaluation evaluation)
            {
                return arguments.Length == 0 ? result : $"{result} {arguments[0]}";
            }
        }

        private static object Evaluate(string text)
        {
            return FlowExpression.Parse(text).Evaluate(new FlowEvaluation(_ => (false, null)));
        }

        /// <summary>
        /// An expression calls a registered function whatever the case of its name, and refuses
        /// more arguments than it takes.
        /// </summary>
        [Fact]
        public void Register_MakesTheFunctionCallable()
        {
            CoreHubFixture.Initialize(nameof(Register_MakesTheFunctionCallable));
            CoreHub.FlowFunctionManager.Register(new Function("testStock", "left"));

            Assert.Equal("left", Evaluate("testStock()"));
            Assert.Equal("left Berlin", Evaluate("TESTSTOCK(\"Berlin\")"));
            Assert.True(FlowFunctions.Exists("teststock"));
            Assert.Null(FlowFunctions.Find("teststock", 2));
            Assert.Contains(CoreHub.FlowFunctionManager.Functions, x => x.Name == "testStock");
        }

        /// <summary>
        /// The functions of the language stay what they are, and a function needs a name.
        /// </summary>
        [Fact]
        public void Register_NeverReplacesTheLanguage()
        {
            CoreHubFixture.Initialize(nameof(Register_NeverReplacesTheLanguage));
            CoreHub.FlowFunctionManager.Register(new Function("upper", "replaced"));

            Assert.Equal("ABC", Evaluate("upper(\"abc\")"));
            Assert.Throws<ArgumentException>(() => CoreHub.FlowFunctionManager.Register(new Function(" ", null)));
        }
    }
}
