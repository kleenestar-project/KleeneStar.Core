using KleeneStar.Core.WebQuickfilter;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Wql;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// Base class of the WQL prompts that query objects. It offers the fields the view forms
    /// of the prompt's classes show as attributes (<see cref="ObjectFieldAttributes"/>) and,
    /// besides the values the framework derives from an attribute's type, suggests values
    /// from the database (keys, summaries, class, workspace, security level and account
    /// names, field values), read for the reader through <see cref="ObjectWqlValues"/>.
    /// </summary>
    public abstract class KleeneStarRestApiObjectWqlPrompt : KleeneStarRestApiWqlPrompt<ObjectEntity>
    {
        /// <summary>
        /// Returns the object kind the prompt queries, or null when it queries every kind.
        /// </summary>
        protected virtual string Kind => null;

        /// <summary>
        /// Creates the parser the prompt suggests with: the framework's, which knows the
        /// registered predicates and the fields of every class, narrowed to the fields the view
        /// forms of the prompt's classes show.
        /// </summary>
        /// <returns>The parser.</returns>
        protected override WqlParser<ObjectEntity> CreateWqlParser()
        {
            var parser = base.CreateWqlParser();
            var shown = ObjectWqlValues.ViewFields(WebEx.CurrentRequest, Kind)
                .Select(x => ObjectFieldAttributes.NameOf(x.Name))
                .ToHashSet(System.StringComparer.OrdinalIgnoreCase);

            foreach (var attribute in parser.RegisteredAttributes.Where(ObjectFieldAttributes.IsField).ToList())
            {
                if (!shown.Contains(attribute.Name))
                {
                    parser.RemoveAttribute(attribute.Name);
                }
            }

            return parser;
        }

        /// <summary>
        /// Parses a submitted statement as the tables and boards that execute it do, with every
        /// field of every class, so the prompt judges a field the view forms do not show as
        /// they would.
        /// </summary>
        /// <param name="parser">The parser of the request, which knows the view fields only.</param>
        /// <param name="wql">The submitted statement.</param>
        /// <param name="request">The request context.</param>
        /// <returns>The parsed statement with its first error, if any.</returns>
        protected override IWqlStatement<ObjectEntity> GetStatement(WqlParser<ObjectEntity> parser, string wql, IRequest request)
        {
            return WqlWithin.CreateParser<ObjectEntity>().Parse(wql);
        }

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

        /// <summary>
        /// Returns the accounts offered after <c>by</c>, the author of a change.
        /// </summary>
        /// <param name="prefix">The part typed so far.</param>
        /// <param name="request">The request.</param>
        /// <returns>The names that begin with the prefix.</returns>
        protected override IEnumerable<string> GetHistoryAuthorSuggestions(string prefix, IRequest request)
        {
            return ObjectWqlValues.Suggest(request, Kind, prefix, "creator");
        }

        /// <summary>
        /// Returns the values of an argument of a predicate: the keys of the objects the reader
        /// may read, the relation types and the directions of <see cref="WqlRelation"/>.
        /// </summary>
        /// <param name="argument">The argument being written.</param>
        /// <param name="prefix">The part typed so far.</param>
        /// <param name="request">The request.</param>
        /// <returns>The values that begin with the prefix.</returns>
        protected override IEnumerable<string> GetArgumentSuggestions(RestApiWqlPromptArgument argument, string prefix, IRequest request)
        {
            var isKey = argument.Index == 0 && new[] { WqlWithin.Name, WqlRelation.LinkedTo, WqlRelation.LinkedChain }
                .Contains(argument.Predicate, System.StringComparer.OrdinalIgnoreCase);

            if (string.Equals(argument.Predicate, WqlLabel.Name, System.StringComparison.OrdinalIgnoreCase))
            {
                return WqlLabel.Suggest(prefix);
            }

            if (argument.Index == 0 && WqlSla.Names.ContainsKey(argument.Predicate ?? ""))
            {
                return WqlSla.Suggest(prefix);
            }

            // a link leads anywhere, so the keys are not narrowed to the workspace and the kind
            // of the prompt
            return isKey
                ? ObjectWqlValues.Suggest(null, null, prefix, "key")
                : WqlRelation.Suggest(argument.Predicate, argument.Index)
                    .Where(x => x.StartsWith((prefix ?? "").Trim(), System.StringComparison.OrdinalIgnoreCase));
        }
    }
}
