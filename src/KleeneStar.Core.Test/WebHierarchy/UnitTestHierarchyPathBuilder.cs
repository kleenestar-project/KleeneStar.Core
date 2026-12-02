using KleeneStar.Core.WebHierarchy;
using KleeneStar.Core.WebHierarchy.Rules;
using KleeneStar.Model.Entities;
using WebExpress.WebApp.WebRelation;

using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.Test.WebHierarchy
{
    /// <summary>
    /// Tests the tree a hierarchy path builds over the rows of a table
    /// (<see cref="HierarchyPathBuilder"/>), with every read answered in memory.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestHierarchyPathBuilder
    {
        /// <summary>
        /// The parent preset draws what the tables drew before paths existed: objects below their
        /// parent, all the way down.
        /// </summary>
        [Fact]
        public void ParentPreset_NestsByParent()
        {
            var a = Obj("A");
            var b = Obj("B", parent: a);
            var c = Obj("C", parent: b);
            var d = Obj("D");

            var tree = Build(HierarchyPathPresets.Parent, [], [a, b, c, d]);

            Assert.Equal("A|D", Keys(tree.Roots));
            Assert.Equal("B", Keys(tree.Roots[0].Children));
            Assert.Equal("C", Keys(tree.Roots[0].Children[0].Children));
            Assert.False(tree.Truncated);
        }

        /// <summary>
        /// A match deep in the tree keeps the rows above it, marked as context.
        /// </summary>
        [Fact]
        public void Filter_KeepsTheAncestorsOfAMatchAsContext()
        {
            var a = Obj("A");
            var b = Obj("B", parent: a);
            var c = Obj("C", parent: b);
            var d = Obj("D");

            var tree = Build(HierarchyPathPresets.Parent, [], [a, b, c, d], matches: [c]);

            var root = Assert.Single(tree.Roots);
            Assert.Equal("A", root.Object.Key);
            Assert.True(root.IsContext);
            Assert.True(root.Children[0].IsContext);
            Assert.False(root.Children[0].Children[0].IsContext);
        }

        /// <summary>
        /// The folder preset shows the objects inside the structure of their classes, and drops
        /// the classes that hold no match.
        /// </summary>
        [Fact]
        public void FoldersPreset_PlacesObjectsInTheirClassesFolders()
        {
            var folder = Cls("Folder");
            var k1 = Cls("K1", parent: folder);
            var k2 = Cls("K2", parent: folder);
            var empty = Cls("Empty");
            var o1 = Obj("O1", k1);
            var o2 = Obj("O2", k1, parent: o1);
            var o3 = Obj("O3", k2);

            var tree = Build(HierarchyPathPresets.Folders, [folder, k1, k2, empty], [o1, o2, o3]);

            var root = Assert.Single(tree.Roots);
            Assert.Equal("Folder", root.Class.Name);
            Assert.Equal("K1|K2", Names(root.Children));
            Assert.Equal("O1", Keys(root.Children[0].Children));
            Assert.Equal("O2", Keys(root.Children[0].Children[0].Children));
            Assert.Equal("O3", Keys(root.Children[1].Children));
        }

        /// <summary>
        /// An object whose parent belongs to another class is shown in its own class, not lost.
        /// </summary>
        [Fact]
        public void FoldersPreset_ObjectOfAnotherClassThanItsParent_StaysInItsClass()
        {
            var k1 = Cls("K1");
            var k2 = Cls("K2");
            var parent = Obj("P", k1);
            var child = Obj("C", k2, parent: parent);

            var tree = Build(HierarchyPathPresets.Folders, [k1, k2], [parent, child]);

            Assert.Equal("K1|K2", Names(tree.Roots));
            Assert.Equal("P", Keys(tree.Roots[0].Children));
            Assert.Empty(tree.Roots[0].Children[0].Children);
            Assert.Equal("C", Keys(tree.Roots[1].Children));
        }

        /// <summary>
        /// A path of class rules only shows the classes, even those without objects.
        /// </summary>
        [Fact]
        public void ClassesOnlyPath_ShowsEveryClass()
        {
            var folder = Cls("Folder");
            var k1 = Cls("K1", parent: folder);
            var empty = Cls("Empty");

            var tree = Build(Path(Deep(ClassStructureRule.RuleKey)), [folder, k1, empty], []);

            Assert.Equal("Empty|Folder", Names(tree.Roots));
            Assert.Equal("K1", Names(tree.Roots[1].Children));
        }

        /// <summary>
        /// A level goes one step down: two levels of class structure show two depths of the
        /// folder tree, not the whole tree.
        /// </summary>
        [Fact]
        public void Level_GoesOneStep()
        {
            var folder = Cls("Folder");
            var k1 = Cls("K1", parent: folder);
            var k2 = Cls("K2", parent: k1);

            var one = Build(Path(Level(ClassStructureRule.RuleKey)), [folder, k1, k2], []);

            Assert.Equal("Folder", Names(one.Roots));
            Assert.Empty(one.Roots[0].Children);

            var two = Build(Path(Level(ClassStructureRule.RuleKey), Level(ClassStructureRule.RuleKey)), [folder, k1, k2], []);

            Assert.Equal("Folder", Names(two.Roots));
            Assert.Equal("K1", Names(two.Roots[0].Children));
            Assert.Empty(two.Roots[0].Children[0].Children);

            var deep = Build(Path(Deep(ClassStructureRule.RuleKey)), [folder, k1, k2], []);

            Assert.Equal("K2", Names(deep.Roots[0].Children[0].Children));
        }

        /// <summary>
        /// Sub-objects go one step per level too; an object the levels do not reach is added at
        /// the end, so no result disappears.
        /// </summary>
        [Fact]
        public void ObjectLevels_GoOneStep_AndAppendWhatTheyDoNotReach()
        {
            var a = Obj("A");
            var b = Obj("B", parent: a);
            var c = Obj("C", parent: b);

            var tree = Build(Path(Level(ObjectHierarchyRule.RuleKey), Level(ObjectHierarchyRule.RuleKey)), [], [a, b, c]);

            Assert.Equal("A|C", Keys(tree.Roots));
            Assert.Equal("B", Keys(tree.Roots[0].Children));
            Assert.Empty(tree.Roots[0].Children[0].Children);
        }

        /// <summary>
        /// The inheritance preset gathers derived classes below their base.
        /// </summary>
        [Fact]
        public void InheritancePreset_NestsDerivedClasses()
        {
            var @base = Cls("Base");
            var derived = Cls("Derived", inherited: @base);
            var o = Obj("O", derived);

            var tree = Build(HierarchyPathPresets.Inheritance, [@base, derived], [o]);

            var root = Assert.Single(tree.Roots);
            Assert.Equal("Base", root.Class.Name);
            Assert.Equal("Derived", Names(root.Children));
            Assert.Equal("O", Keys(root.Children[0].Children));
        }

        /// <summary>
        /// A row a level finds nothing below is carried on to the next level: a class without
        /// derived classes still shows its objects when an inheritance level comes first.
        /// </summary>
        [Fact]
        public void EmptyLevel_CarriesItsRowsOn()
        {
            var plain = Cls("Plain");
            var @base = Cls("Base");
            var derived = Cls("Derived", inherited: @base);
            var o1 = Obj("O1", plain);
            var o2 = Obj("O2", derived);
            var path = Path(Level(ClassStructureRule.RuleKey), Level(InheritanceRule.RuleKey), Level(ObjectHierarchyRule.RuleKey));

            var tree = Build(path, [plain, @base, derived], [o1, o2]);

            var plainRow = Assert.Single(tree.Roots, x => x.IsClass && x.Class.Name == "Plain");
            Assert.Equal("O1", Keys(plainRow.Children));
            var baseRow = Assert.Single(tree.Roots, x => x.IsClass && x.Class.Name == "Base");
            Assert.Equal("Derived", Names(baseRow.Children));
            Assert.Equal("O2", Keys(baseRow.Children[0].Children));
        }

        /// <summary>
        /// The dependency preset unfolds a blocking chain from its head, and the members of the
        /// chain are not listed a second time.
        /// </summary>
        [Fact]
        public void DependenciesPreset_UnfoldsTheChainFromItsHead()
        {
            var a = Obj("A");
            var b = Obj("B");
            var c = Obj("C");
            var d = Obj("D");

            var tree = Build(HierarchyPathPresets.Dependencies, [], [a, b, c, d], relations: [Link(a, b), Link(b, c)]);

            Assert.Equal("A|D", Keys(tree.Roots));
            var chain = tree.Roots[0];
            Assert.Equal("B", Keys(chain.Children));
            Assert.True(chain.Children[0].IsLink);
            Assert.Equal("C", Keys(chain.Children[0].Children));
        }

        /// <summary>
        /// Without the recursive switch a link rule follows one hop.
        /// </summary>
        [Fact]
        public void LinkRule_WithoutRecursion_FollowsOneHop()
        {
            var a = Obj("A");
            var b = Obj("B");
            var c = Obj("C");
            var path = Path(new HierarchyPathLevel { Rules = [new HierarchyPathRule { Key = ObjectLinkRule.RuleKey, RelationTypes = ["blocks"] }] });

            var tree = Build(path, [], [a, b, c], relations: [Link(a, b), Link(b, c)]);

            var root = Assert.Single(tree.Roots, x => x.Object.Key == "A");
            Assert.Equal("B", Keys(root.Children));
            Assert.Empty(root.Children[0].Children);
        }

        /// <summary>
        /// The incoming direction follows links from their target back to their source.
        /// </summary>
        [Fact]
        public void LinkRule_Incoming_FollowsLinksBackwards()
        {
            var a = Obj("A");
            var b = Obj("B");
            var path = Path(new HierarchyPathLevel { Rules = [new HierarchyPathRule { Key = ObjectLinkRule.RuleKey, Direction = HierarchyPathRule.Incoming }] });

            var tree = Build(path, [], [a, b], relations: [Link(a, b)]);

            var root = Assert.Single(tree.Roots);
            Assert.Equal("B", root.Object.Key);
            Assert.Equal("A", Keys(root.Children));
        }

        /// <summary>
        /// Only the chosen relation types are followed.
        /// </summary>
        [Fact]
        public void LinkRule_FollowsOnlyTheChosenTypes()
        {
            var a = Obj("A");
            var b = Obj("B");
            var c = Obj("C");

            var tree = Build(HierarchyPathPresets.Dependencies, [], [a, b, c], relations: [Link(a, b), Link(a, c, "references")]);

            var root = Assert.Single(tree.Roots, x => x.Object.Key == "A");
            Assert.Equal("B", Keys(root.Children));
        }

        /// <summary>
        /// A linked object outside the table is read through the resolver; one the resolver does
        /// not answer (the caller may not read it) is left out.
        /// </summary>
        [Fact]
        public void LinkRule_ReadsLinkedObjectsOutsideTheTable_AndLeavesOutTheUnreadable()
        {
            var a = Obj("A");
            var outside = Obj("OUT");
            var hidden = Obj("HIDDEN");

            var tree = Build(HierarchyPathPresets.Dependencies, [], [a], relations: [Link(a, outside), Link(a, hidden)], readable: [outside]);

            var root = Assert.Single(tree.Roots);
            Assert.Equal("OUT", Keys(root.Children));
        }

        /// <summary>
        /// A ring of links ends where it would return to a row already on its path.
        /// </summary>
        [Fact]
        public void LinkRule_CutsCycles()
        {
            var a = Obj("A");
            var b = Obj("B");

            var tree = Build(HierarchyPathPresets.Dependencies, [], [a, b], relations: [Link(a, b), Link(b, a)]);

            Assert.Equal("A|B", Keys(tree.Roots));
            Assert.Equal("B", Keys(tree.Roots[0].Children));
            Assert.Empty(tree.Roots[0].Children[0].Children);
        }

        /// <summary>
        /// An obsolete relation and a relation to an address are no structure.
        /// </summary>
        [Fact]
        public void LinkRule_IgnoresObsoleteAndWebRelations()
        {
            var a = Obj("A");
            var b = Obj("B");
            var obsolete = Link(a, b);
            obsolete.Status = RelationStatus.Obsolete;
            var web = Link(a, b);
            web.System = RelationSystem.Web;

            var tree = Build(HierarchyPathPresets.Dependencies, [], [a, b], relations: [obsolete, web]);

            Assert.Equal("A|B", Keys(tree.Roots));
            Assert.All(tree.Roots, x => Assert.Empty(x.Children));
        }

        /// <summary>
        /// The filter of a level narrows its rows, keeping a refused row as context of an accepted
        /// one below it.
        /// </summary>
        [Fact]
        public void LevelFilter_NarrowsTheLevel_KeepingRefusedAncestorsAsContext()
        {
            CoreHubFixture.Initialize(nameof(LevelFilter_NarrowsTheLevel_KeepingRefusedAncestorsAsContext));

            var a = Obj("A", summary: "other");
            var b = Obj("B", parent: a, summary: "keep me");
            var c = Obj("C", summary: "other");
            var path = Path(new HierarchyPathLevel { Rules = [new HierarchyPathRule { Key = ObjectHierarchyRule.RuleKey, Recursive = true }], Wql = "Summary ~ \"keep\"" });

            var tree = Build(path, [], [a, b, c], matches: [a, b]);

            var root = Assert.Single(tree.Roots);
            Assert.Equal("A", root.Object.Key);
            Assert.True(root.IsContext);
            Assert.Equal("B", Keys(root.Children));
            Assert.False(root.Children[0].IsContext);
        }

        /// <summary>
        /// A level filter naming object attributes leaves the class rows of the level alone.
        /// </summary>
        [Fact]
        public void LevelFilter_OnObjectAttributes_LeavesClassesAlone()
        {
            CoreHubFixture.Initialize(nameof(LevelFilter_OnObjectAttributes_LeavesClassesAlone));

            var k1 = Cls("K1");
            var o1 = Obj("O1", k1, summary: "keep");
            var o2 = Obj("O2", k1, summary: "drop");
            var path = Path(Level(ClassStructureRule.RuleKey), new HierarchyPathLevel { Rules = [new HierarchyPathRule { Key = ObjectHierarchyRule.RuleKey }], Wql = "Summary ~ \"keep\"" });

            var tree = Build(path, [k1], [o1, o2]);

            var root = Assert.Single(tree.Roots);
            Assert.Equal("O1", Keys(root.Children));
        }

        /// <summary>
        /// A match the path reaches nowhere is added as a row of its own.
        /// </summary>
        [Fact]
        public void UnplacedMatches_AreAddedAtTheEnd()
        {
            var a = Obj("A");
            var b = Obj("B");

            var tree = Build(HierarchyPathPresets.Dependencies, [], [a, b]);

            Assert.Equal("A|B", Keys(tree.Roots));
        }

        /// <summary>
        /// The rows are ordered as the table orders them, classes first by name.
        /// </summary>
        [Fact]
        public void Rows_FollowTheOrderOfTheTable()
        {
            var k = Cls("K");
            var a = Obj("A");
            var b = Obj("B");
            var c = Obj("C");
            var path = Path(new HierarchyPathLevel { Rules = [new HierarchyPathRule { Key = ClassStructureRule.RuleKey }, new HierarchyPathRule { Key = ObjectHierarchyRule.RuleKey }] });

            var tree = HierarchyPathBuilder.Build(path, Context([k], [a, b, c]), [a, b, c], x => x.OrderByDescending(o => o.Key), Rule);

            // the class holds no match and the path yields objects, so it is left out
            Assert.Equal("C|B|A", Keys(tree.Roots));
        }

        /// <summary>
        /// A tree that would outgrow its budget is cut and says so.
        /// </summary>
        [Fact]
        public void Budget_CutsTheTree()
        {
            var objects = Enumerable.Range(1, 10).Select(x => Obj($"O{x}")).ToList();

            var tree = HierarchyPathBuilder.Build(Preset(HierarchyPathPresets.Parent), Context([], objects, budget: 3), objects, resolveRule: Rule);

            Assert.True(tree.Truncated);
            Assert.Equal(3, tree.Roots.Count);
        }

        /// <summary>
        /// A path without a rule the catalog knows builds nothing, which the table reads as the
        /// flat list.
        /// </summary>
        [Fact]
        public void UnknownRules_BuildNothing()
        {
            var tree = HierarchyPathBuilder.Build(Path(Level("nosuchrule")), Context([], [Obj("A")]), [], resolveRule: Rule);

            Assert.Null(tree);
        }

        /// <summary>
        /// Builds the tree of a preset or path over classes and objects.
        /// </summary>
        private static HierarchyBuildResult Build
        (
            string preset,
            IEnumerable<Class> classes,
            IReadOnlyList<ObjectEntity> population,
            IEnumerable<ObjectEntity> matches = null,
            IEnumerable<ObjectRelation> relations = null,
            IEnumerable<ObjectEntity> readable = null
        )
        {
            return Build(Preset(preset), classes, population, matches, relations, readable);
        }

        /// <summary>
        /// Builds the tree of a path over classes and objects.
        /// </summary>
        private static HierarchyBuildResult Build
        (
            HierarchyPathDefinition path,
            IEnumerable<Class> classes,
            IReadOnlyList<ObjectEntity> population,
            IEnumerable<ObjectEntity> matches = null,
            IEnumerable<ObjectRelation> relations = null,
            IEnumerable<ObjectEntity> readable = null
        )
        {
            var tree = HierarchyPathBuilder.Build
            (
                path,
                Context(classes, population, relations, readable),
                matches ?? population,
                x => x.OrderBy(o => o.Key),
                Rule
            );

            Assert.NotNull(tree);

            return tree;
        }

        /// <summary>
        /// Creates a build context answering from memory.
        /// </summary>
        private static HierarchyBuildContext Context
        (
            IEnumerable<Class> classes,
            IEnumerable<ObjectEntity> population,
            IEnumerable<ObjectRelation> relations = null,
            IEnumerable<ObjectEntity> readable = null,
            int budget = HierarchyBuildContext.DefaultBudget
        )
        {
            var links = (relations ?? []).ToList();
            var others = (readable ?? []).ToDictionary(x => x.Id);

            return new HierarchyBuildContext
            (
                classes,
                population,
                ids => links.Where(x => ids.Contains(x.SourceObjectId)),
                ids => links.Where(x => x.TargetObjectId is { } target && ids.Contains(target)),
                ids => ids.Where(others.ContainsKey).Select(x => others[x]),
                budget
            );
        }

        /// <summary>
        /// Returns the rules of the core by key, without a host.
        /// </summary>
        private static IHierarchyRule Rule(string key)
        {
            return key switch
            {
                ClassStructureRule.RuleKey => new ClassStructureRule(),
                InheritanceRule.RuleKey => new InheritanceRule(),
                ObjectHierarchyRule.RuleKey => new ObjectHierarchyRule(),
                ObjectLinkRule.RuleKey => new ObjectLinkRule(),
                _ => null
            };
        }

        /// <summary>
        /// Returns the levels of a preset.
        /// </summary>
        private static HierarchyPathDefinition Preset(string id)
        {
            return HierarchyPathDefinition.Parse(HierarchyPathPresets.Get(id).Definition.ToJson());
        }

        /// <summary>
        /// Creates a path from levels.
        /// </summary>
        private static HierarchyPathDefinition Path(params HierarchyPathLevel[] levels)
        {
            return new HierarchyPathDefinition { Levels = [.. levels] };
        }

        /// <summary>
        /// Creates a level of rules without settings.
        /// </summary>
        private static HierarchyPathLevel Level(params string[] keys)
        {
            return new HierarchyPathLevel { Rules = [.. keys.Select(x => new HierarchyPathRule { Key = x })] };
        }

        /// <summary>
        /// Creates a level of rules unfolding their whole tree within the level.
        /// </summary>
        private static HierarchyPathLevel Deep(params string[] keys)
        {
            return new HierarchyPathLevel { Rules = [.. keys.Select(x => new HierarchyPathRule { Key = x, Recursive = true })] };
        }

        /// <summary>
        /// Creates a class.
        /// </summary>
        private static Class Cls(string name, Class parent = null, Class inherited = null)
        {
            return new Class(Guid.NewGuid()) { Name = name, ParentId = parent?.Id, InheritedId = inherited?.Id };
        }

        /// <summary>
        /// Creates an object.
        /// </summary>
        private static ObjectEntity Obj(string key, Class @class = null, ObjectEntity parent = null, string summary = null)
        {
            return new ObjectEntity(Guid.NewGuid())
            {
                Key = key,
                Summary = summary ?? key,
                Kind = ObjectKind.Issue,
                ClassId = @class?.Id ?? Guid.Empty,
                ParentId = parent?.Id
            };
        }

        /// <summary>
        /// Creates a link.
        /// </summary>
        private static ObjectRelation Link(ObjectEntity source, ObjectEntity target, string type = "blocks")
        {
            return new ObjectRelation(Guid.NewGuid())
            {
                SourceObjectId = source.Id,
                TargetObjectId = target.Id,
                TypeKey = type,
                System = RelationSystem.Object,
                Status = RelationStatus.Active,
                Created = DateTime.UtcNow
            };
        }

        /// <summary>
        /// Returns the keys of object rows.
        /// </summary>
        private static string Keys(IEnumerable<HierarchyNode> nodes)
        {
            return string.Join("|", nodes.Select(x => x.Object?.Key ?? x.Class?.Name));
        }

        /// <summary>
        /// Returns the names of class rows.
        /// </summary>
        private static string Names(IEnumerable<HierarchyNode> nodes)
        {
            return string.Join("|", nodes.Select(x => x.Class?.Name ?? x.Object?.Key));
        }
    }
}
