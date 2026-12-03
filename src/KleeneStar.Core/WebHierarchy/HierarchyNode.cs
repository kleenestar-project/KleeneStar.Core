using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;

using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebHierarchy
{
    /// <summary>
    /// A row of a hierarchical table: a class, an object, a group of objects sharing a value or a
    /// folder of the path, with the rows below it.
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
        /// Returns the group of a group row.
        /// </summary>
        public HierarchyGroup Group { get; private init; }

        /// <summary>
        /// Returns the folder of a folder row.
        /// </summary>
        public HierarchyFolder Folder { get; private init; }

        /// <summary>
        /// Returns whether the row shows a class.
        /// </summary>
        public bool IsClass => Class is not null;

        /// <summary>
        /// Returns whether the row shows an object.
        /// </summary>
        public bool IsObject => Object is not null;

        /// <summary>
        /// Returns whether the row is a group. A group row is structure, like a class row: it
        /// holds the objects of its level that share a value and is never the parent the next
        /// level expands below.
        /// </summary>
        public bool IsGroup => Group is not null;

        /// <summary>
        /// Returns whether the row is a folder of the path, which holds the tree of that folder
        /// when the path has several.
        /// </summary>
        public bool IsFolder => Folder is not null;

        /// <summary>
        /// Returns the id of the class or object, or the id of the group or folder.
        /// </summary>
        public Guid Id => Class?.Id ?? Object?.Id ?? Group?.Id ?? Folder.Id;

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
        /// Returns the row the row hangs below, null at the root.
        /// </summary>
        internal HierarchyNode Parent { get; private set; }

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
        /// Creates a group row.
        /// </summary>
        /// <param name="group">The group.</param>
        /// <returns>The row.</returns>
        public static HierarchyNode Of(HierarchyGroup group)
        {
            ArgumentNullException.ThrowIfNull(group);

            return new HierarchyNode { Group = group };
        }

        /// <summary>
        /// Creates a folder row.
        /// </summary>
        /// <param name="folder">The folder.</param>
        /// <returns>The row.</returns>
        public static HierarchyNode Of(HierarchyFolder folder)
        {
            ArgumentNullException.ThrowIfNull(folder);

            return new HierarchyNode { Folder = folder };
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
            Parent = parent;
        }

        /// <summary>
        /// Places the row and the rows nested below it anew below another parent, as when a
        /// grouping lifts the rows of a level into a group.
        /// </summary>
        /// <param name="parent">The new parent, or null at the root.</param>
        internal void Replace(HierarchyNode parent)
        {
            Place(parent);

            foreach (var child in Children)
            {
                child.Replace(this);
            }
        }

        /// <summary>
        /// Returns a key telling rows of different records apart, classes from objects.
        /// </summary>
        internal (bool, Guid) Key => (IsClass, Id);
    }

    /// <summary>
    /// A folder of a hierarchy path as a row of the table.
    /// </summary>
    /// <param name="Id">The id of the folder row, derived from its position and name.</param>
    /// <param name="Name">The name of the folder.</param>
    /// <param name="Index">The position of the folder in the path, which orders the folder rows.</param>
    public sealed record HierarchyFolder(Guid Id, string Name, int Index);

    /// <summary>
    /// A group of a hierarchical table: the objects of a level that share a value of a column.
    /// </summary>
    /// <param name="Id">
    /// The id of the group row, derived from the row above, the column and the value, so the
    /// same group keeps its id - and its expanded state - from one answer to the next.
    /// </param>
    /// <param name="Field">The id of the column grouped by.</param>
    /// <param name="Value">The value the objects share; blank for those without a value.</param>
    /// <param name="Label">The value as the table shows it.</param>
    public sealed record HierarchyGroup(Guid Id, string Field, string Value, string Label)
    {
        /// <summary>
        /// Returns whether the group holds the objects without a value.
        /// </summary>
        public bool IsEmpty => string.IsNullOrWhiteSpace(Value);
    }
}
