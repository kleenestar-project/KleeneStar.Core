using KleeneStar.Core.WebExpression;
using System.Collections.Generic;
using WebExpress.WebCore.WebComponent;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// The functions the plugins add to the flow language (<see cref="IFlowFunction"/>).
    /// </summary>
    public interface IFlowFunctionManager : IComponentManager
    {
        /// <summary>
        /// Gets the functions ordered by name.
        /// </summary>
        IEnumerable<IFlowFunction> Functions { get; }

        /// <summary>
        /// Registers a function that is no type of a plugin (a test's stand-in). A function class
        /// of a plugin is found without this call.
        /// </summary>
        /// <param name="function">The function.</param>
        void Register(IFlowFunction function);

        /// <summary>
        /// Returns the function of a name, ignoring case and surrounding blanks.
        /// </summary>
        /// <param name="name">The name.</param>
        /// <returns>The function, or <see langword="null"/>.</returns>
        IFlowFunction Get(string name);
    }
}
