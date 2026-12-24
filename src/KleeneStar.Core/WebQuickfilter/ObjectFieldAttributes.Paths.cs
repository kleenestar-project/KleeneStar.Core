using KleeneStar.Core.WebPermission;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using WebExpress.WebIndex.Queries;
using WebExpress.WebIndex.Wql;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebQuickfilter
{
    /// <summary>
    /// Paths into the objects a reference names: <c>Manufacturer.Description</c>,
    /// <c>Manufacturer.Workspace.Name</c>, <c>StorageLocation.Supplier.Summary</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A reference field is a path attribute (<see cref="IWqlPathAttribute{TIndexItem}"/>):
    /// after its name and a dot a statement names a member of the objects it names, either
    /// a property of the object (a path of properties, as on the object itself) or a field of
    /// their classes. A field that is again a reference continues the path, so a path may be
    /// of any length. The members of a path are those of every class; an object whose class
    /// has no such field holds no value.
    /// </para>
    /// <para>
    /// Only the targets the reader may read are followed (<c>ObjectManager</c>, which applies
    /// the security levels and the read permissions), so a path reveals nothing of a hidden
    /// object. A reference to several objects meets a condition when one of them does, a
    /// reference to none (or to none the reader may read) compares as no value. The
    /// conditions are resolved when the statement is built, as those on fields, into the set
    /// of the objects that meet them.
    /// </para>
    /// </remarks>
    public static partial class ObjectFieldAttributes
    {
        /// <summary>
        /// Reads the values objects compare as.
        /// </summary>
        private interface IObjectValues
        {
            /// <summary>
            /// Returns the values objects compare as.
            /// </summary>
            /// <param name="objectIds">The objects.</param>
            /// <returns>The values by object; an object without a value is absent or empty.</returns>
            IReadOnlyDictionary<Guid, IReadOnlyList<object>> ValuesOf(IReadOnlyCollection<Guid> objectIds);
        }

        /// <summary>
        /// Returns the names a path into an object may continue with: the properties of the
        /// object a statement may name, then the fields.
        /// </summary>
        /// <param name="catalog">The attributes of the fields.</param>
        /// <returns>The names.</returns>
        private static IReadOnlyList<string> ObjectMembers(IReadOnlyList<IWqlAttribute<ObjectEntity>> catalog)
        {
            return
            [
                .. WqlPropertyMembers.Of(typeof(ObjectEntity))
                    .Where(x => !IsCollection(x.PropertyType))
                    .Select(x => x.Name)
                    .Concat(catalog.Select(x => x.Name).OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
            ];
        }

        /// <summary>
        /// Resolves a path over an object: a path of properties, a field, or a reference field
        /// followed by a path over the objects it names.
        /// </summary>
        /// <param name="path">The path, of one segment or more separated by dots.</param>
        /// <param name="catalog">The attributes of the fields a segment may name.</param>
        /// <returns>The step, or null when the path names nothing.</returns>
        private static PathStep StepOf(string path, IReadOnlyList<IWqlAttribute<ObjectEntity>> catalog)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return null;
            }

            var dot = path.IndexOf('.');
            var head = (dot < 0 ? path : path[..dot]).Trim();
            var rest = dot < 0 ? null : path[(dot + 1)..];

            // a property of the object takes precedence over a field, as on the object itself
            if (WqlPropertyMembers.Of(typeof(ObjectEntity)).Any(x => string.Equals(x.Name, head, StringComparison.OrdinalIgnoreCase)))
            {
                return PropertyStep(path);
            }

            var field = catalog.FirstOrDefault(x => string.Equals(x.Name, head, StringComparison.OrdinalIgnoreCase));

            if (field is null)
            {
                return null;
            }

            if (rest is null)
            {
                return field is IObjectValues values
                    ? new PathStep(values, field.Type, field.Name, field as ReferenceAttribute)
                    : null;
            }

            if (field is not ReferenceAttribute reference)
            {
                return null;
            }

            var inner = StepOf(rest, catalog);

            return inner is null
                ? null
                : new PathStep(new ReferenceValues(reference.ReferenceIds, inner.Values), inner.Type, reference.Name + "." + inner.Path, inner.Reference);
        }

        /// <summary>
        /// Resolves a path of properties of an object. A path that ends in an object compares
        /// as the property its type marks as its text, if any; an editor document compares as
        /// its words.
        /// </summary>
        /// <param name="path">The path.</param>
        /// <returns>The step, or null when a segment names no property or the path ends in a
        /// collection.</returns>
        private static PathStep PropertyStep(string path)
        {
            var item = Expression.Parameter(typeof(ObjectEntity), "x");
            Expression current = item;
            var names = new List<string>();

            foreach (var segment in path.Split('.'))
            {
                var type = Nullable.GetUnderlyingType(current.Type) ?? current.Type;
                var property = WqlPropertyMembers.Of(type)
                    .FirstOrDefault(x => string.Equals(x.Name, segment.Trim(), StringComparison.OrdinalIgnoreCase));

                if (property is null)
                {
                    return null;
                }

                names.Add(property.Name);
                current = Access(current, property, current != item);
            }

            var text = WqlPropertyMembers.TextOf(current.Type);

            if (text is not null)
            {
                current = Access(current, text, true);
            }

            if (IsCollection(current.Type))
            {
                return null;
            }

            var lifted = Lift(current.Type);

            if (current.Type != lifted)
            {
                current = Expression.Convert(current, lifted);
            }

            return new PathStep(new PropertyValues(Expression.Lambda(current, item)), lifted, string.Join(".", names), null);
        }

        /// <summary>
        /// Reads a property of an object, as null where the object is absent.
        /// </summary>
        /// <param name="instance">The object.</param>
        /// <param name="property">The property.</param>
        /// <param name="guard">True if the object may be absent.</param>
        /// <returns>The access.</returns>
        private static Expression Access(Expression instance, PropertyInfo property, bool guard)
        {
            if (Nullable.GetUnderlyingType(instance.Type) is not null)
            {
                instance = Expression.Property(instance, nameof(Nullable<int>.Value));
            }

            Expression access = Expression.Property(instance, property);

            if (!guard || instance.Type.IsValueType)
            {
                return access;
            }

            var type = Lift(access.Type);

            return Expression.Condition
            (
                Expression.Equal(instance, Expression.Constant(null, instance.Type)),
                Expression.Constant(null, type),
                access.Type == type ? access : Expression.Convert(access, type)
            );
        }

        /// <summary>
        /// Returns the type that can hold no value: a value type as its nullable form.
        /// </summary>
        /// <param name="type">The type.</param>
        /// <returns>The type.</returns>
        private static Type Lift(Type type)
        {
            return type.IsValueType && Nullable.GetUnderlyingType(type) is null
                ? typeof(Nullable<>).MakeGenericType(type)
                : type;
        }

        /// <summary>
        /// Returns whether a type is a collection, which no condition compares.
        /// </summary>
        /// <param name="type">The type.</param>
        /// <returns>True for a collection other than a text.</returns>
        private static bool IsCollection(Type type)
        {
            return type != typeof(string) && typeof(IEnumerable).IsAssignableFrom(type);
        }

        /// <summary>
        /// A resolved path over an object.
        /// </summary>
        /// <param name="Values">Reads the values the path compares as.</param>
        /// <param name="Type">The type the values compare as.</param>
        /// <param name="Path">The path as the members spell it.</param>
        /// <param name="Reference">The reference field the path ends in, which a longer path
        /// continues, or null.</param>
        private sealed record PathStep(IObjectValues Values, Type Type, string Path, ReferenceAttribute Reference);

        /// <summary>
        /// Reads a path of properties of objects, in the store.
        /// </summary>
        /// <param name="selector">The access of the path, a lambda over the object.</param>
        private sealed class PropertyValues(LambdaExpression selector) : IObjectValues
        {
            /// <summary>
            /// Returns the values of the path, read in one query; a text as its words.
            /// </summary>
            /// <param name="objectIds">The objects, which the reader may read.</param>
            /// <returns>The values by object.</returns>
            public IReadOnlyDictionary<Guid, IReadOnlyList<object>> ValuesOf(IReadOnlyCollection<Guid> objectIds)
            {
                var ids = objectIds.Distinct().ToList();

                if (ids.Count == 0)
                {
                    return new Dictionary<Guid, IReadOnlyList<object>>();
                }

                var item = selector.Parameters[0];
                var projection = Expression.Lambda<Func<ObjectEntity, Projection>>
                (
                    Expression.MemberInit
                    (
                        Expression.New(typeof(Projection)),
                        Expression.Bind(typeof(Projection).GetProperty(nameof(Projection.Id)), Expression.Property(item, nameof(ObjectEntity.Id))),
                        Expression.Bind(typeof(Projection).GetProperty(nameof(Projection.Value)), Expression.Convert(ObjectReferenceGuard.Guard(selector.Body), typeof(object)))
                    ),
                    item
                );

                using var db = ModelHub.CreateDbContext();

                return db.Objects
                    .Where(x => ids.Contains(x.Id))
                    .Select(projection)
                    .ToList()
                    .Select(x => (x.Id, Value: x.Value is string text ? ToText(text) : x.Value))
                    .Where(x => x.Value is not null)
                    .ToDictionary(x => x.Id, x => (IReadOnlyList<object>)[x.Value]);
            }
        }

        /// <summary>
        /// A row of a projection of a path.
        /// </summary>
        private sealed class Projection
        {
            /// <summary>
            /// Returns or sets the id of the object.
            /// </summary>
            public Guid Id { get; set; }

            /// <summary>
            /// Returns or sets the value of the path.
            /// </summary>
            public object Value { get; set; }
        }

        /// <summary>
        /// Reads a path over the objects references name.
        /// </summary>
        /// <param name="referenceIds">The reference fields.</param>
        /// <param name="inner">Reads the path over the named objects.</param>
        private sealed class ReferenceValues(Guid[] referenceIds, IObjectValues inner) : IObjectValues
        {
            /// <summary>
            /// Returns the values of the path over the readable objects each object's reference
            /// names, all of them for a reference to several objects.
            /// </summary>
            /// <param name="objectIds">The objects that hold the references.</param>
            /// <returns>The values by object.</returns>
            public IReadOnlyDictionary<Guid, IReadOnlyList<object>> ValuesOf(IReadOnlyCollection<Guid> objectIds)
            {
                var fields = referenceIds.ToList();
                var objects = objectIds.Distinct().ToList();
                var result = new Dictionary<Guid, IReadOnlyList<object>>();

                if (objects.Count == 0)
                {
                    return result;
                }

                var targetsOf = CoreHub.ValueManager
                    .GetValues(new Query<Value>().Where(x => fields.Contains(x.FieldId) && objects.Contains(x.ObjectId) && x.Data != null && x.Data != ""))
                    .GroupBy(x => x.ObjectId)
                    .ToDictionary(x => x.Key, x => ReferencedIds(x.First().Data) ?? []);
                var targets = targetsOf.Values.SelectMany(x => x).Distinct().ToList();

                if (targets.Count == 0)
                {
                    return result;
                }

                // only the objects the reader may read are followed
                var readable = CoreHub.ObjectManager
                    .GetObjectIds(new Query<ObjectEntity>().Where(x => targets.Contains(x.Id)))
                    .ToHashSet();
                var values = inner.ValuesOf(readable);

                foreach (var (source, named) in targetsOf)
                {
                    var found = named
                        .Where(readable.Contains)
                        .SelectMany(x => values.TryGetValue(x, out var value) ? value : [])
                        .ToList();

                    if (found.Count > 0)
                    {
                        result[source] = found;
                    }
                }

                return result;
            }
        }

        /// <summary>
        /// The attribute of the reference fields of one name: compared as the summaries of the
        /// objects they name, and the start of paths into them.
        /// </summary>
        /// <param name="plain">The attribute of the fields, which compares the summaries.</param>
        /// <param name="referenceIds">The fields of the name that are references.</param>
        /// <param name="catalog">The attributes of the fields a path into the objects names.</param>
        private sealed class ReferenceAttribute(IWqlResolvedAttribute<ObjectEntity> plain, Guid[] referenceIds,
            IReadOnlyList<IWqlAttribute<ObjectEntity>> catalog)
            : IWqlResolvedAttribute<ObjectEntity>, IWqlPathAttribute<ObjectEntity>, IFieldAttribute, IObjectValues
        {
            /// <summary>
            /// Returns the name a statement writes.
            /// </summary>
            public string Name => plain.Name;

            /// <summary>
            /// Returns the type the values compare as, text.
            /// </summary>
            public Type Type => plain.Type;

            /// <summary>
            /// Returns the fields of the name that are references.
            /// </summary>
            public Guid[] ReferenceIds { get; } = referenceIds;

            /// <summary>
            /// Gets the fields of the name, references and others alike.
            /// </summary>
            public IReadOnlyList<Guid> FieldIds => ((IFieldAttribute)plain).FieldIds;

            /// <summary>
            /// Returns the conversion of stored values into the values they compare as.
            /// </summary>
            /// <param name="rows">The stored values the conversion will see.</param>
            /// <returns>The conversion.</returns>
            public Func<Value, IEnumerable<object>> Comparer(IReadOnlyList<Value> rows)
            {
                return ((IFieldAttribute)plain).Comparer(rows);
            }

            /// <summary>
            /// Returns the names a path continues with: the properties of an object and the
            /// fields of the classes.
            /// </summary>
            public IEnumerable<string> Members => ObjectMembers(Catalog);

            /// <summary>
            /// Returns the attributes of the fields a path into the objects names.
            /// </summary>
            public IReadOnlyList<IWqlAttribute<ObjectEntity>> Catalog { get; } = catalog;

            /// <summary>
            /// Returns the attribute of a path into the objects the references name.
            /// </summary>
            /// <param name="path">The path after the name and its dot.</param>
            /// <returns>The attribute, or null when the path names nothing.</returns>
            public IWqlAttribute<ObjectEntity> Member(string path)
            {
                var step = StepOf(path, Catalog);

                return step is null
                    ? null
                    : new PathAttribute(this, step.Path, step.Type, new ReferenceValues(ReferenceIds, step.Values), step.Reference is not null);
            }

            /// <summary>
            /// Builds the expression that reads the summaries of an object's targets.
            /// </summary>
            /// <param name="item">The parameter of the object.</param>
            /// <returns>The expression.</returns>
            public Expression ToExpression(ParameterExpression item)
            {
                return plain.ToExpression(item);
            }

            /// <summary>
            /// Resolves a condition on the summaries of the targets.
            /// </summary>
            /// <param name="item">The parameter of the object.</param>
            /// <param name="condition">The condition as a test of the value.</param>
            /// <returns>The membership test.</returns>
            public Expression Resolve(ParameterExpression item, LambdaExpression condition)
            {
                return plain.Resolve(item, condition);
            }

            /// <summary>
            /// Returns the summaries of the targets of objects.
            /// </summary>
            /// <param name="objectIds">The objects.</param>
            /// <returns>The summaries by object.</returns>
            public IReadOnlyDictionary<Guid, IReadOnlyList<object>> ValuesOf(IReadOnlyCollection<Guid> objectIds)
            {
                return ((IObjectValues)plain).ValuesOf(objectIds);
            }
        }

        /// <summary>
        /// The attribute of a path into the objects a reference names.
        /// </summary>
        /// <param name="head">The reference the path starts with.</param>
        /// <param name="path">The path after the reference, as the members spell it.</param>
        /// <param name="type">The type the values compare as.</param>
        /// <param name="values">Reads the values of the path for the objects holding the reference.</param>
        /// <param name="continues">True if the path ends in a reference, which a longer path continues.</param>
        private sealed class PathAttribute(ReferenceAttribute head, string path, Type type, IObjectValues values, bool continues)
            : IWqlResolvedAttribute<ObjectEntity>, IWqlPathAttribute<ObjectEntity>
        {
            private static readonly MethodInfo ContainsMethod = typeof(Enumerable).GetMethods()
                .First(x => x.Name == nameof(Enumerable.Contains) && x.GetParameters().Length == 2)
                .MakeGenericMethod(typeof(Guid));

            private static readonly MethodInfo ReadMethod = typeof(PathAttribute).GetMethod(nameof(Read));

            /// <summary>
            /// Returns the name a statement writes, the whole path.
            /// </summary>
            public string Name { get; } = head.Name + "." + path;

            /// <summary>
            /// Returns the type the values compare as.
            /// </summary>
            public Type Type { get; } = type;

            /// <summary>
            /// Returns the names a path continues with, where it ends in a reference.
            /// </summary>
            public IEnumerable<string> Members => continues ? ObjectMembers(head.Catalog) : [];

            /// <summary>
            /// Returns the attribute of a longer path, where this one ends in a reference.
            /// </summary>
            /// <param name="rest">The path after this one and its dot.</param>
            /// <returns>The attribute, or null.</returns>
            public IWqlAttribute<ObjectEntity> Member(string rest)
            {
                return continues ? head.Member(path + "." + rest) : null;
            }

            /// <summary>
            /// Builds the expression that reads the value of an object, once per object.
            /// </summary>
            /// <param name="item">The parameter of the object.</param>
            /// <returns>The expression.</returns>
            public Expression ToExpression(ParameterExpression item)
            {
                return Expression.Convert(Expression.Call(Expression.Constant(this), ReadMethod, item), Type);
            }

            /// <summary>
            /// Reads the value of an object: the one value, several texts joined.
            /// </summary>
            /// <param name="item">The object.</param>
            /// <returns>The value, or null.</returns>
            public object Read(ObjectEntity item)
            {
                if (item is null || !values.ValuesOf([item.Id]).TryGetValue(item.Id, out var found) || found.Count == 0)
                {
                    return null;
                }

                return Type == typeof(string) && found.Count > 1
                    ? string.Join(", ", found)
                    : found[0];
            }

            /// <summary>
            /// Evaluates a condition against the values of the path of every object holding the
            /// reference and answers the membership in the objects that meet it. An object
            /// without a value meets the condition as the value none does; one with several
            /// meets it when one of them does.
            /// </summary>
            /// <param name="item">The parameter of the object.</param>
            /// <param name="condition">The condition as a test of the value.</param>
            /// <returns>The membership test.</returns>
            public Expression Resolve(ParameterExpression item, LambdaExpression condition)
            {
                var value = Expression.Parameter(typeof(object), "value");
                var test = Expression.Lambda<Func<object, bool>>(Expression.Invoke(condition, Expression.Convert(value, Type)), value).Compile();

                bool Meets(object candidate)
                {
                    try
                    {
                        return test(candidate);
                    }
                    catch (Exception ex) when (ex is NullReferenceException or InvalidOperationException or FormatException or InvalidCastException)
                    {
                        return false;
                    }
                }

                var fields = head.ReferenceIds.ToList();
                var holders = CoreHub.ValueManager
                    .GetValues(new Query<Value>().Where(x => fields.Contains(x.FieldId) && x.Data != null && x.Data != ""))
                    .Select(x => x.ObjectId)
                    .Distinct()
                    .ToList();
                var found = values.ValuesOf(holders);
                var none = Meets(null);
                var set = holders
                    .Where(x => (found.TryGetValue(x, out var list) && list.Count > 0 ? list.Any(Meets) : none) != none)
                    .ToHashSet();

                // held by an object, so a store receives the ids as a parameter
                var contains = Expression.Call(ContainsMethod, Expression.Property(Expression.Constant(new IdSet(set)), nameof(IdSet.Ids)),
                    Expression.Property(item, nameof(ObjectEntity.Id)));

                return none ? Expression.Not(contains) : contains;
            }
        }
    }
}
