using KleeneStar.Core.WebExpression;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using WebExpress.WebCore;
using WebExpress.WebCore.WebComponent;
using WebExpress.WebCore.WebPlugin;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// The functions the plugins add to the flow language, collected by WebExpress's
    /// <see cref="PluginTypeCatalog{TItem}"/>: every <b>public sealed</b>
    /// <see cref="IFlowFunction"/> with a public parameterless constructor.
    /// </summary>
    /// <remarks>
    /// An expression calling a function whose plugin is gone is reported like one calling a
    /// function that never existed. Without a host <see cref="CoreHub.FlowFunctionManager"/>
    /// answers from a detached manager.
    /// </remarks>
    public sealed class FlowFunctionManager : IFlowFunctionManager
    {
        private readonly PluginTypeCatalog<IFlowFunction> _catalog = new(x => Normalize(x.Name));

        /// <summary>
        /// Initializes a new instance of the manager. Invoked by WebExpress via reflection.
        /// </summary>
        /// <param name="componentHub">The component hub, or <see langword="null"/> without a host.</param>
        /// <param name="httpServerContext">The HTTP server context, or <see langword="null"/>.</param>
        [SuppressMessage("CodeQuality", "IDE0051:Remove unused private members", Justification = "Used via reflection.")]
        private FlowFunctionManager(IComponentHub componentHub, IHttpServerContext httpServerContext)
        {
            if (componentHub?.PluginManager is not null)
            {
                _catalog.Attach(componentHub, httpServerContext);
            }
            else
            {
                _catalog.Collect(typeof(FlowFunctionManager).Assembly);
            }
        }

        /// <summary>
        /// Creates a manager outside a host, for <see cref="CoreHub"/> before or without one.
        /// </summary>
        /// <returns>A manager knowing the core's functions.</returns>
        internal static FlowFunctionManager CreateDetached()
        {
            return new FlowFunctionManager(null, null);
        }

        /// <summary>
        /// Gets the functions ordered by name.
        /// </summary>
        public IEnumerable<IFlowFunction> Functions => [.. _catalog.Items.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)];

        /// <summary>
        /// Registers a function that is no type of a plugin (a test's stand-in). A function class
        /// of a plugin is found without this call.
        /// </summary>
        /// <param name="function">The function.</param>
        public void Register(IFlowFunction function)
        {
            ArgumentNullException.ThrowIfNull(function);

            if (Normalize(function.Name) is null)
            {
                throw new ArgumentException("A function must carry a name.", nameof(function));
            }

            _catalog.Register(function);
        }

        /// <summary>
        /// Returns the function of a name, ignoring case and surrounding blanks.
        /// </summary>
        /// <param name="name">The name.</param>
        /// <returns>The function, or <see langword="null"/>.</returns>
        public IFlowFunction Get(string name)
        {
            var normalized = Normalize(name);

            return normalized is null ? null : _catalog.Find(normalized);
        }

        /// <summary>
        /// Returns the name a function is filed under.
        /// </summary>
        /// <param name="name">The name. May be null.</param>
        /// <returns>The name, trimmed and in lower case, or <see langword="null"/> for a blank one.</returns>
        private static string Normalize(string name)
        {
            return string.IsNullOrWhiteSpace(name) ? null : name.Trim().ToLowerInvariant();
        }

        /// <summary>
        /// Stops following the plugins.
        /// </summary>
        public void Dispose()
        {
            _catalog.Dispose();
        }
    }
}
