using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;

using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebHierarchy
{
    /// <summary>
    /// A row of a hierarchical table: a class or an object, with the rows below it.
    /// </summary>
    /// <remarks>
    /// The same class or object can appear below several rows - an object linked from two
    /// others, a class reached through its folder and its base - so a node is a place in the
    /// tree, not the record itself.
    /// </remarks>
    public sealed class HierarchyNode
    {
        private HashSet<Guid> _path;

        /// <summary>
        /// Returns the class of a class row.
        /// </summary>
        public Class Class { get; private init; }

        /// <summary>
        /// Returns the object of an object row.
        /// </summary>
        public ObjectEntity Object { get; private init; }

        /// <summary>
        /// Returns whether the row shows a class.
        /// </summary>
        public bool IsClass => Class is not null;

        /// <summary>
        /// Returns the id of the class or object.
        /// </summary>
        public Guid Id => Class?.Id ?? Object.Id;

        /// <summary>
        /// Returns whether the row was reached through a link. A linked record hangs below the
        /// object that links to it and is shown with it, whatever the filters of the table say,
        /// because it is attached information rather than a result of the table.
        /// </summary>
        public bool IsLink { get; private init; }

        /// <summary>
        /// Returns whether the row is shown only so the path to a row below it stays intact.
        /// </summary>
        public bool IsContext { get; internal set; }

        /// <summary>
        /// Returns the rows below.
        /// </summary>
        public List<HierarchyNode> Children { get; } = [];

        /// <summary>
        /// Returns the depth of the row, zero at the root.
        /// </summary>
        public int Depth { get; internal set; }

        /// <summary>
        /// Gets or sets the index of the level that produced the row.
        /// </summary>
        internal int Level { get; set; }

        /// <summary>
        /// Gets or sets whether the filter of the row's level refused it; such a row stays only
        /// as context of a row below it that the filter accepted.
        /// </summary>
        internal bool Refused { get; set; }

        /// <summary>
        /// Gets or sets whether the row holds a result of the table, itself or below it.
        /// </summary>
        internal bool Relevant { get; set; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        private HierarchyNode()
        {
        }

        /// <summary>
        /// Creates a class row.
        /// </summary>
        /// <param name="class">The class.</param>
        /// <returns>The row.</returns>
        public static HierarchyNode Of(Class @class)
        {
            ArgumentNullException.ThrowIfNull(@class);

            return new HierarchyNode { Class = @class };
        }

        /// <summary>
        /// Creates an object row.
        /// </summary>
        /// <param name="object">The object.</param>
        /// <param name="link">Whether the object was reached through a link.</param>
        /// <returns>The row.</returns>
        public static HierarchyNode Of(ObjectEntity @object, bool link = false)
        {
            ArgumentNullException.ThrowIfNull(@object);

            return new HierarchyNode { Object = @object, IsLink = link };
        }

        /// <summary>
        /// Returns whether a class or object is this row or one above it, which is where a cycle
        /// would close.
        /// </summary>
        /// <param name="id">The id.</param>
        /// <returns>True when the id is on the path to this row.</returns>
        public bool OnPath(Guid id)
        {
            return _path?.Contains(id) == true;
        }

        /// <summary>
        /// Places the row below a parent, recording the path to it.
        /// </summary>
        /// <param name="parent">The parent, or null at the root.</param>
        internal void Place(HierarchyNode parent)
        {
            _path = parent?._path is null ? [] : new HashSet<Guid>(parent._path);
            _path.Add(Id);
            Depth = parent is null ? 0 : parent.Depth + 1;
        }

        /// <summary>
        /// Returns a key telling rows of different records apart, classes from objects.
        /// </summary>
        internal (bool, Guid) Key => (IsClass, Id);
    }
}
