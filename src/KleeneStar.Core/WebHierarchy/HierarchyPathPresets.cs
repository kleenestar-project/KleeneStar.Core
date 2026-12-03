using KleeneStar.Core.WebHierarchy.Rules;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;

namespace KleeneStar.Core.WebHierarchy
{
    /// <summary>
    /// The hierarchy paths every table offers without anyone defining them. Most readers only
    /// ever pick one of these; the path editor is for those who need more.
    /// </summary>
    /// <remarks>
    /// The presets are built in, not stored: they cannot be edited or deleted, and they follow
    /// the rules of the release. Their ids carry the prefix <c>hp_</c> but never
    /// <see cref="HierarchyPath.IdPrefix"/>, so they cannot be mistaken for a stored path.
    /// </remarks>
    public static class HierarchyPathPresets
    {
        /// <summary>
        /// The id of the preset drawing no tree: the flat list. It stands among the presets so
        /// the chip lists it with an icon under the built-in section; the chip's own entry for
        /// none is hidden where this preset is offered (<c>kleenestar.css</c>).
        /// </summary>
        public const string Flat = "hp_flat";

        /// <summary>
        /// The id of the preset showing the objects inside the class structure.
        /// </summary>
        public const string ClassStructure = "hp_classstructure";

        /// <summary>
        /// The id of the preset showing the objects below their classes, ordered by inheritance.
        /// </summary>
        public const string Inheritance = "hp_inheritance";

        /// <summary>
        /// The id of the preset nesting objects below their parent (sub-objects), which is what
        /// the tables showed before paths existed and therefore their default.
        /// </summary>
        public const string Parent = "hp_parent";

        /// <summary>
        /// Returns the presets in the order the chip lists them.
        /// </summary>
        public static IReadOnlyList<HierarchyPathPreset> All { get; } =
        [
            new(Flat, "kleenestar.core:hierarchypath.preset.flat", "list", null),
            new(ClassStructure, "kleenestar.core:hierarchypath.preset.classstructure", "folder-tree",
                Path(Level(Rule(ClassStructureRule.RuleKey)), Level(Rule(ObjectHierarchyRule.RuleKey)))),
            new(Inheritance, "kleenestar.core:hierarchypath.preset.inheritance", new WebExpress.WebUI.WebIcon.IconInheritance().Symbol,
                Path(Level(Rule(InheritanceRule.RuleKey)), Level(Rule(ObjectHierarchyRule.RuleKey)))),
            new(Parent, "kleenestar.core:hierarchypath.preset.parent", "sitemap",
                Path(Level(Rule(ObjectHierarchyRule.RuleKey))))
        ];

        /// <summary>
        /// Returns the preset of an id, ignoring case.
        /// </summary>
        /// <param name="id">The id.</param>
        /// <returns>The preset, or null.</returns>
        public static HierarchyPathPreset Get(string id)
        {
            return string.IsNullOrWhiteSpace(id)
                ? null
                : All.FirstOrDefault(x => string.Equals(x.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Creates a path of one folder from levels.
        /// </summary>
        private static HierarchyPathDefinition Path(params HierarchyPathLevel[] levels)
        {
            return HierarchyPathDefinition.Of(levels);
        }

        /// <summary>
        /// Creates a level from rules.
        /// </summary>
        private static HierarchyPathLevel Level(params HierarchyPathRule[] rules)
        {
            return new HierarchyPathLevel { Rules = [.. rules] };
        }

        /// <summary>
        /// Creates a rule unfolding its whole tree within its level.
        /// </summary>
        private static HierarchyPathRule Rule(string key)
        {
            return new HierarchyPathRule { Key = key, Recursive = true };
        }
    }

    /// <summary>
    /// A built-in hierarchy path.
    /// </summary>
    /// <param name="Id">The option id.</param>
    /// <param name="Label">The label as an internationalization key.</param>
    /// <param name="Icon">The icon name.</param>
    /// <param name="Definition">The levels of the path; null for the flat list.</param>
    public sealed record HierarchyPathPreset(string Id, string Label, string Icon, HierarchyPathDefinition Definition);
}
