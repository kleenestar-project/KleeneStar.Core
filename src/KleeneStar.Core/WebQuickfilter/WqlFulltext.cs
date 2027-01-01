using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebIndex;
using WebExpress.WebCore;
using WebExpress.WebIndex.Wql;
using WebExpress.WebIndex.Wql.Predicate;
using WebExpress.WebIndex.Wql.Ranking;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebQuickfilter
{
    /// <summary>
    /// The WQL predicate <c>fulltext("server")</c>, true for every object that contains the text
    /// somewhere (<see cref="ObjectFulltext"/>), its short form <c>~ "server"</c>, and the order by
    /// relevance (<c>kleenestar.search.md</c>).
    /// </summary>
    /// <remarks>
    /// The short form belongs to WebIndex, which reads a condition that begins with <c>~</c> as a
    /// call of the predicate the application names. Both forms are therefore one condition.
    /// <para>
    /// The relevance (<c>order by relevance</c>, and the order of every statement that uses
    /// <c>~</c> or <c>fulltext</c> and names none) weighs a text found in the key or the title more
    /// than one found elsewhere. It is computed from the conditions of the statement, which are
    /// bound to what the reader may read, so an order tells nothing the conditions do not.
    /// </para>
    /// </remarks>
    public static class WqlFulltext
    {
        /// <summary>
        /// The name of the predicate.
        /// </summary>
        public const string Name = "fulltext";

        /// <summary>
        /// The name of the order by relevance.
        /// </summary>
        public const string Relevance = "relevance";

        /// <summary>
        /// Gets the predicate.
        /// </summary>
        public static IWqlTextPredicate<ObjectEntity> Predicate { get; } = new WqlTextPredicate<ObjectEntity>(Name, Bind);

        /// <summary>
        /// Gets the order by relevance. Objects of the same weight stand changed last first; the
        /// id keeps pages apart where even that is the same.
        /// </summary>
        public static IWqlRanking<ObjectEntity> Ranking { get; } = new WqlTextRanking<ObjectEntity>
        (
            Relevance,
            [nameof(ObjectEntity.Key), nameof(ObjectEntity.Summary)],
            (x => x.Updated, true),
            (x => x.Id, false)
        );

        /// <summary>
        /// Registers the predicate, its short form and the order with the index manager of the
        /// host. Without a host nothing is registered.
        /// </summary>
        public static void Register()
        {
            var manager = WebEx.ComponentHub?.GetComponentManager<IndexManager>();

            manager?.RegisterWqlPredicate(Predicate);
            manager?.RegisterWqlTextPredicate<ObjectEntity>(Name);
            manager?.RegisterWqlRanking(Ranking);
        }

        /// <summary>
        /// Adds the predicate, its short form and the order to a parser that does not know them
        /// yet.
        /// </summary>
        /// <param name="parser">The parser over objects.</param>
        public static void Apply(WqlParser<ObjectEntity> parser)
        {
            if (!parser.PredicateNames.Contains(Name, StringComparer.OrdinalIgnoreCase))
            {
                parser.RegisterPredicate(Predicate);
            }

            parser.TextPredicate ??= Name;
            parser.Ranking ??= Ranking;
        }

        /// <summary>
        /// Binds a call to the objects that contain its text.
        /// </summary>
        /// <param name="arguments">The arguments.</param>
        /// <returns>The hits.</returns>
        private static WqlTextHits<ObjectEntity> Bind(IReadOnlyList<object> arguments)
        {
            if (arguments is not { Count: 1 } || arguments[0] is not string text)
            {
                throw new WqlPredicateArgumentException("kleenestar.core:wql.fulltext.arguments");
            }

            // every object contains the empty text, which nobody means by it
            if (string.IsNullOrWhiteSpace(text))
            {
                throw new WqlPredicateArgumentException("kleenestar.core:wql.fulltext.empty");
            }

            var (ids, prominent) = ObjectFulltext.Find(text);

            return WqlTextHits<ObjectEntity>.Of(ids, prominent);
        }
    }
}
