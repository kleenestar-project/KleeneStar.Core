using KleeneStar.Core.WebManager;
using System;
using System.Collections.Generic;
using WebExpress.WebCore.WebMessage;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebContent
{
    /// <summary>
    /// Lets the objects of a plugin's kind be created by a caller that has no form. The core
    /// does not know what a kind needs beyond an object, an appointment its time, a poll its
    /// options; a caller of that sort (the MCP server) collects the creators.
    /// </summary>
    /// <remarks>
    /// Items are the <c>public sealed</c> classes implementing the contract with a public
    /// parameterless constructor. The object itself is created by the caller through
    /// <see cref="ObjectWriter"/>, which also asked for the permission to create in the class; a
    /// creator adds what its kind keeps beside the object.
    /// </remarks>
    public interface IObjectKindCreator
    {
        /// <summary>
        /// Gets the key of the kind, in lower case ("appointment").
        /// </summary>
        string Kind { get; }

        /// <summary>
        /// Gets what is created, in English.
        /// </summary>
        string Description { get; }

        /// <summary>
        /// Gets the arguments the kind takes besides those of every object.
        /// </summary>
        IReadOnlyList<ObjectArgument> Arguments { get; }

        /// <summary>
        /// Checks the arguments before anything is written.
        /// </summary>
        /// <param name="arguments">The arguments.</param>
        /// <param name="request">The request, for the caller.</param>
        /// <param name="identityId">The acting identity.</param>
        /// <returns>
        /// What completes the object once it was created. It answers what was stored, for the
        /// caller to show.
        /// </returns>
        /// <exception cref="ObjectWriteException">An argument is refused.</exception>
        Func<ObjectEntity, object> Prepare(IObjectArguments arguments, IRequest request, Guid identityId);
    }
}
