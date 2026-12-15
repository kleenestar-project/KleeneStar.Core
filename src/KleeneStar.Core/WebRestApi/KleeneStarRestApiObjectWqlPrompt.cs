using System.Collections.Generic;
using System.Linq;
using WebExpress.WebCore;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// Base class of the WQL prompts that query objects. Besides the values the framework
    /// derives from an attribute's type, it suggests values from the database (keys,
    /// summaries, class, workspace, security level and account names), read for the
    /// reader through <see cref="ObjectWqlValues"/>.
    /// </summary>
    public abstract class KleeneStarRestApiObjectWqlPrompt : KleeneStarRestApiWqlPrompt<ObjectEntity>
    {
        /// <summary>
        /// Returns the object kind the prompt queries, or null when it queries every kind.
        /// </summary>
        protected virtual string Kind => null;

        /// <summary>
        /// Returns the database values of the attribute that match what has been typed.
        /// </summary>
        /// <param name="prefix">What has been typed of the value so far.</param>
        /// <param name="attribute">The attribute the value is compared with, or null where a
        /// value belongs to no attribute (an argument of a predicate).</param>
        /// <returns>The values; empty for an attribute without database values.</returns>
        protected override IEnumerable<string> GetSuggestions(string prefix, string attribute)
        {
            // the framework asks without the request, which the scope (the route's workspace)
            // and the reader's permissions are taken from
            return base.GetSuggestions(prefix, attribute)
                .Concat(ObjectWqlValues.Suggest(WebEx.CurrentRequest, Kind, prefix, attribute));
        }
    }
}
