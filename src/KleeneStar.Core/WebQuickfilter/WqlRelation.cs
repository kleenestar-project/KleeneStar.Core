using KleeneStar.Core.WebManager;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebIndex;
using WebExpress.WebCore;
using WebExpress.WebIndex.Queries;
using WebExpress.WebIndex.Wql;
using WebExpress.WebIndex.Wql.Predicate;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebQuickfilter
{
    /// <summary>
    /// The WQL predicates over the relations between objects: <c>linkedTo("KEY")</c>,
    /// <c>hasLink()</c>, <c>linkedWith(Class.Name = "Server")</c> and
    /// <c>linkedChain("KEY", "blocks")</c> (<c>kleenestar.relation.md</c>).
    /// </summary>
    /// <remarks>
    /// Each takes the key of a relation type and a direction as further, optional arguments. The
    /// direction is told of the object that is found: <c>outgoing</c> finds the sources of the
    /// relations, <c>incoming</c> their targets, no direction both; a symmetric type has none.
    /// An obsolete relation and one to an address outside the installation do not count.
    /// <para>
    /// A call is bound to the ids of the objects it holds for, like <see cref="WqlWithin"/>. Both
    /// ends of a relation are read through the object manager, at every step of a chain as well:
    /// a relation to an object the reader may not read would otherwise reveal that it exists.
    /// </para>
    /// </remarks>
    public static class WqlRelation
    {
        /// <summary>
        /// The predicate of the objects linked with the object of a key.
        /// </summary>
        public const string LinkedTo = "linkedTo";

        /// <summary>
        /// The predicate of the objects that are linked at all.
        /// </summary>
        public const string HasLink = "hasLink";

        /// <summary>
        /// The predicate of the objects linked with an object a query finds.
        /// </summary>
        public const string LinkedWith = "linkedWith";

        /// <summary>
        /// The predicate of the objects a chain of relations leads to.
        /// </summary>
        public const string LinkedChain = "linkedChain";

        /// <summary>
        /// The direction of an object that is the source of the relation.
        /// </summary>
        public const string Outgoing = "outgoing";

        /// <summary>
        /// The direction of an object that is the target of the relation.
        /// </summary>
        public const string Incoming = "incoming";

        /// <summary>
        /// How deeply queries written as a text may be nested in each other. A text is parsed by
        /// a parser of its own, whose limits know nothing of the statement around it.
        /// </summary>
        private const int MaxTextDepth = 3;

        [ThreadStatic]
        private static int _textDepth;

        /// <summary>
        /// Gets the predicates.
        /// </summary>
        public static IReadOnlyList<IWqlPredicate<ObjectEntity>> Predicates { get; } =
        [
            new WqlIdPredicate<ObjectEntity>(LinkedTo, BindLinkedTo),
            new WqlIdPredicate<ObjectEntity>(HasLink, BindHasLink),
            new WqlIdPredicate<ObjectEntity>(LinkedWith, BindLinkedWith, index => index == 0),
            new WqlIdPredicate<ObjectEntity>(LinkedChain, BindLinkedChain)
        ];

        /// <summary>
        /// Registers the predicates with the index manager of the host. Without a host nothing is
        /// registered.
        /// </summary>
        public static void Register()
        {
            var manager = WebEx.ComponentHub?.GetComponentManager<IndexManager>();

            foreach (var predicate in Predicates)
            {
                manager?.RegisterWqlPredicate(predicate);
            }
        }

        /// <summary>
        /// Adds the predicates to a parser that does not know them yet.
        /// </summary>
        /// <param name="parser">The parser over objects.</param>
        public static void Apply(WqlParser<ObjectEntity> parser)
        {
            var known = parser.PredicateNames.ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var predicate in Predicates.Where(x => !known.Contains(x.Name)))
            {
                parser.RegisterPredicate(predicate);
            }
        }

        /// <summary>
        /// Returns the values a prompt offers for an argument of a predicate, beside the keys of
        /// the objects: the keys of the active relation types, and the directions.
        /// </summary>
        /// <param name="predicate">The name of the predicate, in any casing.</param>
        /// <param name="index">The position of the argument, from zero.</param>
        /// <returns>The values; none for an argument that is neither.</returns>
        public static IEnumerable<string> Suggest(string predicate, int index)
        {
            var name = Predicates.FirstOrDefault(x => string.Equals(x.Name, predicate, StringComparison.OrdinalIgnoreCase))?.Name;

            // the type is the first argument of hasLink and the second of the others
            return name is null ? [] : (name == HasLink ? index : index - 1) switch
            {
                0 => CoreHub.ObjectRelationTypeManager.GetRelationTypes().Where(x => x.Active && IsObjectType(x)).Select(x => x.Key),
                1 => [Outgoing, Incoming],
                _ => []
            };
        }

        /// <summary>
        /// Binds <c>linkedTo("KEY" [, "type" [, "direction"]])</c>.
        /// </summary>
        /// <param name="arguments">The arguments.</param>
        /// <returns>The ids of the objects linked with the object of the key.</returns>
        private static IEnumerable<Guid> BindLinkedTo(IReadOnlyList<object> arguments)
        {
            const string usage = "linkedTo(\"KEY\", \"type\", \"direction\")";

            var key = Key(arguments, usage);
            var link = Link.Read(arguments, 1, usage);

            // an unknown and an unreadable key are answered alike
            return CoreHub.ObjectManager.GetObjectByKey(key) is { } root
                ? Readable(link.Ends(new HashSet<Guid> { root.Id }).Where(x => x != root.Id))
                : [];
        }

        /// <summary>
        /// Binds <c>hasLink(["type" [, "direction"]])</c>.
        /// </summary>
        /// <param name="arguments">The arguments.</param>
        /// <returns>The ids of the objects that have such a link.</returns>
        private static IEnumerable<Guid> BindHasLink(IReadOnlyList<object> arguments)
        {
            var link = Link.Read(arguments, 0, "hasLink(\"type\", \"direction\")");
            var pairs = CoreHub.ObjectRelationManager.GetLinks(link.Type);
            var readable = Readable(pairs.SelectMany(x => new[] { x.SourceId, x.TargetId }));

            return link.Ends(readable, pairs).Where(readable.Contains);
        }

        /// <summary>
        /// Binds <c>linkedWith(condition [, "type" [, "direction"]])</c>, the condition written as
        /// it is or as a text.
        /// </summary>
        /// <param name="arguments">The arguments.</param>
        /// <returns>The ids of the objects linked with one the condition holds for.</returns>
        private static IEnumerable<Guid> BindLinkedWith(IReadOnlyList<object> arguments)
        {
            const string usage = "linkedWith(Class.Name = \"Server\", \"type\", \"direction\")";

            if (arguments is not { Count: > 0 })
            {
                throw Refuse("arguments", usage);
            }

            var link = Link.Read(arguments, 1, usage);
            var query = arguments[0] switch
            {
                WqlSubquery<ObjectEntity> subquery => subquery.ToQuery(WqlQueryMode.Translatable),
                string text => Parse(text),
                _ => throw Refuse("arguments", usage)
            };

            return Readable(link.Ends(CoreHub.ObjectManager.GetObjectIds(query).ToHashSet()));
        }

        /// <summary>
        /// Binds <c>linkedChain("KEY", "type" [, "direction"])</c>: the relations are followed from
        /// object to object, and each object is visited once, so a circle ends the walk.
        /// </summary>
        /// <param name="arguments">The arguments.</param>
        /// <returns>The ids of the objects the chain leads to, without the one it starts from.</returns>
        private static IEnumerable<Guid> BindLinkedChain(IReadOnlyList<object> arguments)
        {
            const string usage = "linkedChain(\"KEY\", \"type\", \"direction\")";

            var key = Key(arguments, usage);
            var link = Link.Read(arguments, 1, usage);

            // following every type at once would reach whatever is connected in any way
            if (link.Type is null)
            {
                throw Refuse("arguments", usage);
            }

            if (CoreHub.ObjectManager.GetObjectByKey(key) is not { } root)
            {
                return [];
            }

            var visited = new HashSet<Guid> { root.Id };
            IReadOnlySet<Guid> frontier = new HashSet<Guid> { root.Id };

            while (frontier.Count > 0)
            {
                // an object the reader may not read ends its branch
                frontier = Readable(link.Ends(frontier).Where(x => !visited.Contains(x)));
                visited.UnionWith(frontier);
            }

            visited.Remove(root.Id);

            return visited;
        }

        /// <summary>
        /// Parses a query written as a text.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <returns>The query.</returns>
        private static IQuery<ObjectEntity> Parse(string text)
        {
            if (_textDepth >= MaxTextDepth)
            {
                throw Refuse("depth", MaxTextDepth);
            }

            _textDepth++;

            try
            {
                var statement = WqlWithin.CreateParser<ObjectEntity>().Parse(text);

                if (statement.HasErrors)
                {
                    // the reason of the inner query is the reason of the outer one
                    throw new WqlPredicateArgumentException(statement.Error.Message, [.. statement.Error.Arguments]);
                }

                // a condition selects the linked objects; an order or a limit has no meaning here
                return statement.Filter is not null && statement.Order is null && statement.Partitioning is null
                    ? statement.ToQuery(WqlQueryMode.Translatable)
                    : throw Refuse("condition");
            }
            finally
            {
                _textDepth--;
            }
        }

        /// <summary>
        /// Reads the object key a call begins with.
        /// </summary>
        /// <param name="arguments">The arguments.</param>
        /// <param name="usage">The form of the call, for the refusal.</param>
        /// <returns>The key.</returns>
        private static string Key(IReadOnlyList<object> arguments, string usage)
        {
            return arguments is { Count: > 0 } && arguments[0] is string key && !string.IsNullOrWhiteSpace(key)
                ? key.Trim()
                : throw Refuse("arguments", usage);
        }

        /// <summary>
        /// Narrows ids to the objects the reader may read.
        /// </summary>
        /// <param name="ids">The ids.</param>
        /// <returns>The ids of the readable objects.</returns>
        private static HashSet<Guid> Readable(IEnumerable<Guid> ids)
        {
            var result = new HashSet<Guid>();

            // chunked for the parameter limit of SQL Server, as the relations are
            foreach (var chunk in ids.Distinct().Chunk(500))
            {
                result.UnionWith(CoreHub.ObjectManager.GetObjectIds(new Query<ObjectEntity>().Where(x => chunk.Contains(x.Id))));
            }

            return result;
        }

        /// <summary>
        /// Determines whether a relation type joins objects, not an object and an address.
        /// </summary>
        /// <param name="type">The type.</param>
        /// <returns>True for a type of the native system.</returns>
        private static bool IsObjectType(ObjectRelationType type)
        {
            return string.IsNullOrWhiteSpace(type.System)
                || string.Equals(type.System, WebExpress.WebApp.WebRelation.RelationSystem.Object, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Creates the refusal of a call.
        /// </summary>
        /// <param name="reason">The last part of the i18n key.</param>
        /// <param name="values">The values of its placeholders.</param>
        /// <returns>The exception.</returns>
        private static WqlPredicateArgumentException Refuse(string reason, params object[] values)
        {
            return new WqlPredicateArgumentException($"kleenestar.core:wql.relation.{reason}", values);
        }

        /// <summary>
        /// The relations a call asks about.
        /// </summary>
        /// <param name="Type">The key of the relation type, or null for every type.</param>
        /// <param name="Sources">Whether the sources of the relations are found.</param>
        /// <param name="Targets">Whether the targets of the relations are found.</param>
        /// <param name="Symmetric">The keys of the types that read alike from both ends, whatever the direction.</param>
        private sealed record Link(string Type, bool Sources, bool Targets, IReadOnlySet<string> Symmetric)
        {
            /// <summary>
            /// Reads the type and the direction of a call; a blank or missing one asks for all.
            /// </summary>
            /// <param name="arguments">The arguments.</param>
            /// <param name="index">The position of the type.</param>
            /// <param name="usage">The form of the call, for the refusal.</param>
            /// <returns>The relations asked about.</returns>
            public static Link Read(IReadOnlyList<object> arguments, int index, string usage)
            {
                if (arguments.Count > index + 2 || arguments.Skip(index).Any(x => x is not (null or string)))
                {
                    throw Refuse("arguments", usage);
                }

                var name = (arguments.ElementAtOrDefault(index) as string)?.Trim();
                var direction = (arguments.ElementAtOrDefault(index + 1) as string)?.Trim();
                var types = CoreHub.ObjectRelationTypeManager.GetRelationTypes().ToList();
                var type = string.IsNullOrEmpty(name)
                    ? null
                    : types.FirstOrDefault(x => IsObjectType(x) && string.Equals(x.Key, name, StringComparison.OrdinalIgnoreCase))
                        ?? throw Refuse("type", name);

                var outgoing = string.Equals(direction, Outgoing, StringComparison.OrdinalIgnoreCase);
                var incoming = string.Equals(direction, Incoming, StringComparison.OrdinalIgnoreCase);

                if (!string.IsNullOrEmpty(direction) && !outgoing && !incoming)
                {
                    throw Refuse("direction", direction);
                }

                return new Link(type?.Key, !incoming, !outgoing,
                    types.Where(x => x.Symmetric).Select(x => x.Key).ToHashSet(StringComparer.OrdinalIgnoreCase));
            }

            /// <summary>
            /// Returns the objects at the other end of the relations of some objects.
            /// </summary>
            /// <param name="ids">The ids of the objects.</param>
            /// <param name="pairs">The relations if they are read already, else null.</param>
            /// <returns>The ids at the other ends, not narrowed to the reader.</returns>
            public HashSet<Guid> Ends(IReadOnlySet<Guid> ids, IEnumerable<ObjectLink> pairs = null)
            {
                var result = new HashSet<Guid>();

                foreach (var pair in pairs ?? CoreHub.ObjectRelationManager.GetLinks(Type, ids))
                {
                    // a symmetric relation reads alike from both ends, whichever it was created
                    // from, also where the call names no type
                    var symmetric = Symmetric.Contains(pair.TypeKey);

                    if ((Sources || symmetric) && ids.Contains(pair.TargetId))
                    {
                        result.Add(pair.SourceId);
                    }

                    if ((Targets || symmetric) && ids.Contains(pair.SourceId))
                    {
                        result.Add(pair.TargetId);
                    }
                }

                return result;
            }
        }
    }
}
