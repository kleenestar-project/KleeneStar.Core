using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;

namespace KleeneStar.Core.WebHierarchy.Rules
{
    /// <summary>
    /// Nests classes by inheritance (<c>Class.InheritedId</c>): the derived classes below the
    /// base class whose fields and properties they inherit, so a domain's specializations
    /// gather below what they have in common.
    /// </summary>
    /// <remarks>
    /// At the root the rule yields the classes that derive from none; below a class it yields
    /// the classes derived from it. A level goes one step down; with
    /// <see cref="HierarchyPathRule.Recursive"/> every derived class is nested all the way down.
    /// Below an object it yields nothing.
    /// </remarks>
    public sealed class InheritanceRule : IHierarchyRule
    {
        /// <summary>
        /// The key of the rule.
        /// </summary>
        public const string RuleKey = "inheritance";

        /// <summary>
        /// Returns the key a stored path names the rule by: <see cref="RuleKey"/>.
        /// </summary>
        public string Key => RuleKey;

        /// <summary>
        /// Returns the label of the rule as an internationalization key.
        /// </summary>
        public string Label => "kleenestar.core:hierarchypath.rule.inheritance.label";

        /// <summary>
        /// Returns the one-line explanation the path editor shows beside the rule, as an
        /// internationalization key.
        /// </summary>
        public string Description => "kleenestar.core:hierarchypath.rule.inheritance.description";

        /// <summary>
        /// Returns the icon name of the rule.
        /// </summary>
        public string Icon => new WebExpress.WebUI.WebIcon.IconInheritance().Symbol;

        /// <summary>
        /// Returns the position of the rule in the editor.
        /// </summary>
        public int Order => 2;

        /// <summary>
        /// Returns whether the rule yields class rows.
        /// </summary>
        public bool YieldsClasses => true;

        /// <summary>
        /// Returns whether the rule yields object rows.
        /// </summary>
        public bool YieldsObjects => false;

        /// <summary>
        /// Returns whether the rule yields anything below an object row. A rule between classes
        /// does not, so the editor refuses it on a level that follows object rows only.
        /// </summary>
        public bool AppliesBelowObjects => false;

        /// <summary>
        /// Returns whether the rule follows links and therefore takes relation types and a
        /// direction. Every rule takes the recursive switch: off, a level goes one step; on, the
        /// rule nests its whole tree (a folder tree, a chain of links) within the level.
        /// </summary>
        public bool FollowsLinks => false;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public InheritanceRule()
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
        public IEnumerable<HierarchyNode> Expand(HierarchyNode parent, HierarchyPathRule settings, HierarchyBuildContext context)
        {
            if (parent is { IsClass: false })
            {
                return [];
            }

            // a level is one step; the recursive switch unfolds the whole tree within the level
            return Nest(parent, parent?.Class.Id, settings?.Recursive == true, context);
        }

        /// <summary>
        /// Builds the rows of the classes derived from a class, with their own derived classes
        /// when the whole tree is wanted.
        /// </summary>
        /// <param name="parent">The row the classes hang below, or null at the root.</param>
        /// <param name="baseId">The base class, or null for the classes deriving from none.</param>
        /// <param name="deep">Whether the derived classes are nested all the way down.</param>
        /// <param name="context">The context of the build.</param>
        /// <returns>The rows.</returns>
        private static List<HierarchyNode> Nest(HierarchyNode parent, Guid? baseId, bool deep, HierarchyBuildContext context)
        {
            var result = new List<HierarchyNode>();

            foreach (var @class in context.ClassesDerivedFrom(baseId))
            {
                var node = HierarchyNode.Of(@class);

                if (!context.Admit(parent, node))
                {
                    continue;
                }

                if (deep)
                {
                    node.Children.AddRange(Nest(node, @class.Id, deep, context));
                }

                result.Add(node);
            }

            return result;
        }
    }
}
