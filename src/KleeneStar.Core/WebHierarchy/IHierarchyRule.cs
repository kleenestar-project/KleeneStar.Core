using KleeneStar.Model.Entities;
using System.Collections.Generic;

namespace KleeneStar.Core.WebHierarchy
{
    /// <summary>
    /// A relationship of the data model a hierarchy path can nest by: one rule of a level, which
    /// yields the rows below a row of the level above.
    /// </summary>
    /// <remarks>
    /// The rules are an extension point: every <b>public sealed</b> implementation with a public
    /// parameterless constructor is collected by <see cref="WebManager.IHierarchyRuleManager"/>.
    /// The core ships the four relationships of its model - class structure, inheritance, object
    /// hierarchy and object links (see <c>kleenestar.hierarchyview.md</c>); a plugin can add one
    /// that follows a relationship of its own. A rule never filters by the level's WQL or by the
    /// table's filters: the builder does, once for every rule.
    /// </remarks>
    public interface IHierarchyRule
    {
        /// <summary>
        /// Returns the key a stored path names the rule by, for example <c>objecthierarchy</c>.
        /// </summary>
        string Key { get; }

        /// <summary>
        /// Returns the label of the rule as an internationalization key.
        /// </summary>
        string Label { get; }

        /// <summary>
        /// Returns the one-line explanation the path editor shows beside the rule, as an
        /// internationalization key.
        /// </summary>
        string Description { get; }

        /// <summary>
        /// Returns the icon name of the rule.
        /// </summary>
        string Icon { get; }

        /// <summary>
        /// Returns the position of the rule in the editor.
        /// </summary>
        int Order { get; }

        /// <summary>
        /// Returns whether the rule yields class rows.
        /// </summary>
        bool YieldsClasses { get; }

        /// <summary>
        /// Returns whether the rule yields object rows.
        /// </summary>
        bool YieldsObjects { get; }

        /// <summary>
        /// Returns whether the rule yields anything below an object row. A rule between classes
        /// does not, so the editor refuses it on a level that follows object rows only.
        /// </summary>
        bool AppliesBelowObjects { get; }

        /// <summary>
        /// Returns whether the rule follows links and therefore takes relation types and a
        /// direction. Every rule takes the recursive switch: off, a level goes one step; on, the
        /// rule nests its whole tree (a folder tree, a chain of links) within the level.
        /// </summary>
        bool FollowsLinks { get; }

        /// <summary>
        /// Loads in one go what <see cref="Expand"/> will ask for the parents of a level, so a
        /// level of a hundred rows costs one read rather than a hundred. The default loads
        /// nothing.
        /// </summary>
        /// <param name="parents">The rows the level is expanded below; empty at the root.</param>
        /// <param name="settings">The settings of the rule in the path.</param>
        /// <param name="context">The context of the build.</param>
        void Prefetch(IReadOnlyList<HierarchyNode> parents, HierarchyPathRule settings, HierarchyBuildContext context)
        {
        }

        /// <summary>
        /// Returns the rows the rule places directly below a row, each with the rows the rule
        /// nests below it within the same level (a folder tree, a chain of links). Every row is
        /// admitted through <see cref="HierarchyBuildContext.Admit"/>, which keeps cycles,
        /// depth and size in bounds.
        /// </summary>
        /// <param name="parent">The row of the level above, or null at the root.</param>
        /// <param name="settings">The settings of the rule in the path.</param>
        /// <param name="context">The context of the build.</param>
        /// <returns>The rows.</returns>
        IEnumerable<HierarchyNode> Expand(HierarchyNode parent, HierarchyPathRule settings, HierarchyBuildContext context);
    }
}
