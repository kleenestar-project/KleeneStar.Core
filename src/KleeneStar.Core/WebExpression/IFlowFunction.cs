namespace KleeneStar.Core.WebExpression
{
    /// <summary>
    /// A function a plugin adds to the flow language - the expressions of automation rules and of
    /// import mappings.
    /// </summary>
    /// <remarks>
    /// Every <b>public sealed</b> class implementing the contract with a public parameterless
    /// constructor is collected by <see cref="WebManager.IFlowFunctionManager"/>. A function is
    /// pure: it reads its arguments and what is stored and writes nothing, because an expression
    /// is evaluated as often as it is needed. The functions of the language itself
    /// (<see cref="FlowFunctions"/>) cannot be replaced.
    /// </remarks>
    public interface IFlowFunction
    {
        /// <summary>
        /// Gets the name an expression calls the function by, compared ignoring case.
        /// </summary>
        string Name { get; }

        /// <summary>
        /// Gets the fewest arguments.
        /// </summary>
        int Min => 0;

        /// <summary>
        /// Gets the most arguments.
        /// </summary>
        int Max => 0;

        /// <summary>
        /// Computes the result.
        /// </summary>
        /// <param name="arguments">The arguments.</param>
        /// <param name="evaluation">The evaluation; <c>target</c> is the object the expression is
        /// about, where there is one.</param>
        /// <returns>The result: a text, a <see cref="decimal"/>, a <see cref="bool"/>, a
        /// <see cref="System.DateTime"/>, an object, a list, or <see langword="null"/>.</returns>
        object Invoke(object[] arguments, FlowEvaluation evaluation);
    }
}
