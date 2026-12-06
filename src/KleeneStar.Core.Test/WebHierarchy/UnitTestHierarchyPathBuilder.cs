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
        /// The class structure preset shows the objects inside the structure of their classes, and drops
        /// the classes that hold no match.
        /// </summary>
        [Fact]
        public void ClassStructurePreset_PlacesObjectsInTheirClassesFolders()
        {
            var folder = Cls("Folder");
            var k1 = Cls("K1", parent: folder);
            var k2 = Cls("K2", parent: folder);
            var empty = Cls("Empty");
            var o1 = Obj("O1", k1);
            var o2 = Obj("O2", k1, parent: o1);
            var o3 = Obj("O3", k2);

            var tree = Build(HierarchyPathPresets.ClassStructure, [folder, k1, k2, empty], [o1, o2, o3]);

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
        public void ClassStructurePreset_ObjectOfAnotherClassThanItsParent_StaysInItsClass()
        {
            var k1 = Cls("K1");
            var k2 = Cls("K2");
            var parent = Obj("P", k1);
            var child = Obj("C", k2, parent: parent);

            var tree = Build(HierarchyPathPresets.ClassStructure, [k1, k2], [parent, child]);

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
        /// A recursive link rule unfolds a blocking chain from its head, and the members of the
        /// chain are not listed a second time.
        /// </summary>
        [Fact]
        public void BlockingChain_UnfoldsTheChainFromItsHead()
        {
            var a = Obj("A");
            var b = Obj("B");
            var c = Obj("C");
            var d = Obj("D");

            var tree = Build(BlockingChains(), [], [a, b, c, d], relations: [Link(a, b), Link(b, c)]);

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

            var tree = Build(BlockingChains(), [], [a, b, c], relations: [Link(a, b), Link(a, c, "references")]);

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

            var tree = Build(BlockingChains(), [], [a], relations: [Link(a, outside), Link(a, hidden)], readable: [outside]);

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

            var tree = Build(BlockingChains(), [], [a, b], relations: [Link(a, b), Link(b, a)]);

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

            var tree = Build(BlockingChains(), [], [a, b], relations: [obsolete, web]);

            Assert.Equal("A|B", Keys(tree.Roots));
            Assert.All(tree.Roots, x => Assert.Empty(x.Children));
        }

        /// <summary>
        /// The filter of the folder narrows its rows, keeping a refused row as context of an
        /// accepted one below it.
        /// </summary>
        [Fact]
        public void FolderFilter_NarrowsTheRows_KeepingRefusedAncestorsAsContext()
        {
            CoreHubFixture.Initialize(nameof(FolderFilter_NarrowsTheRows_KeepingRefusedAncestorsAsContext));

            var a = Obj("A", summary: "other");
            var b = Obj("B", parent: a, summary: "keep me");
            var c = Obj("C", summary: "other");
            var path = Filtered(Path(Deep(ObjectHierarchyRule.RuleKey)), "Summary ~ \"keep\"");

            var tree = Build(path, [], [a, b, c], matches: [a, b]);

            var root = Assert.Single(tree.Roots);
            Assert.Equal("A", root.Object.Key);
            Assert.True(root.IsContext);
            Assert.Equal("B", Keys(root.Children));
            Assert.False(root.Children[0].IsContext);
        }

        /// <summary>
        /// An exact folder filter leaves one blocking chain visible and removes unrelated issues.
        /// </summary>
        [Fact]
        public void FolderFilter_ExcludesUnrelatedChainsAndUnplacedIssues()
        {
            // arrange
            CoreHubFixture.Initialize(nameof(FolderFilter_ExcludesUnrelatedChainsAndUnplacedIssues));
            var rootIssue = Obj("DEV-15019");
            var blocked = Obj("DEV-15018");
            var further = Obj("DEV-15017");
            var otherRoot = Obj("DEV-15016");
            var otherBlocked = Obj("DEV-15015");
            var unplaced = Obj("DEV-15014");
            var path = Filtered(BlockingChains(), "Key = \"DEV-15019\"");

            // act
            var tree = Build(path, [], [rootIssue, blocked, further, otherRoot, otherBlocked, unplaced],
                relations: [Link(rootIssue, blocked), Link(blocked, further), Link(otherRoot, otherBlocked)]);

            // validation
            var root = Assert.Single(tree.Roots);
            Assert.Equal(rootIssue.Id, root.Id);
            var child = Assert.Single(root.Children);
            Assert.Equal(blocked.Id, child.Id);
            Assert.Equal(further.Id, Assert.Single(child.Children).Id);
        }

        /// <summary>
        /// A folder filter naming object attributes leaves the class rows alone.
        /// </summary>
        [Fact]
        public void FolderFilter_OnObjectAttributes_LeavesClassesAlone()
        {
            CoreHubFixture.Initialize(nameof(FolderFilter_OnObjectAttributes_LeavesClassesAlone));

            var k1 = Cls("K1");
            var o1 = Obj("O1", k1, summary: "keep");
            var o2 = Obj("O2", k1, summary: "drop");
            var path = Filtered(Path(Level(ClassStructureRule.RuleKey), Level(ObjectHierarchyRule.RuleKey)), "Summary ~ \"keep\"");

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

            var tree = Build(BlockingChains(), [], [a, b]);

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
        /// A level of a group alone groups the table's objects by the value of the column, the
        /// objects without a value last.
        /// </summary>
        [Fact]
        public void GroupLevel_GroupsTheObjectsByValue_TheEmptyGroupLast()
        {
            var a = Obj("A", summary: "Open");
            var b = Obj("B", summary: "Closed");
            var c = Obj("C", summary: "open");
            var d = Obj("D", summary: "");

            var tree = Build(Path(Group("status")), [], [a, b, c, d], groupValue: BySummary);

            Assert.True(tree.Roots.All(x => x.IsGroup));
            Assert.Equal("Closed|Open|", string.Join("|", tree.Roots.Select(x => x.Group.Value)));
            Assert.Equal("A|C", Keys(tree.Roots[1].Children));
            Assert.Equal("D", Keys(tree.Roots[2].Children));
            Assert.True(tree.Roots[2].Group.IsEmpty);
        }

        /// <summary>
        /// A group beside a relationship groups the rows the relationship placed, each keeping the
        /// rows nested below it within the level.
        /// </summary>
        [Fact]
        public void Group_BesideARelationship_GroupsItsTopRows_KeepingTheirTree()
        {
            var a = Obj("A", summary: "x");
            var b = Obj("B", parent: a, summary: "y");
            var c = Obj("C", summary: "y");

            var level = new HierarchyPathLevel
            {
                Rules =
                [
                    new HierarchyPathRule { Key = ObjectHierarchyRule.RuleKey, Recursive = true },
                    new HierarchyPathRule { Key = HierarchyPathRule.GroupKey, Field = "status" }
                ]
            };

            var tree = Build(Path(level), [], [a, b, c], groupValue: BySummary);

            Assert.Equal("x|y", string.Join("|", tree.Roots.Select(x => x.Group.Value)));
            Assert.Equal("A", Keys(tree.Roots[0].Children));
            Assert.Equal("B", Keys(tree.Roots[0].Children[0].Children));
            Assert.Equal("C", Keys(tree.Roots[1].Children));
            Assert.Equal(2, tree.Roots[0].Children[0].Children[0].Depth);
        }

        /// <summary>
        /// The groups of consecutive levels nest in the order of the levels.
        /// </summary>
        [Fact]
        public void GroupsOfConsecutiveLevels_NestInTheirOrder()
        {
            var a = Obj("A", summary: "x");
            var b = Obj("B", summary: "y");

            var tree = Build(Path(Group("kind"), Group("status")), [], [a, b], groupValue: (field, item) => field == "kind" ? ("issue", "Issue") : (item.Summary, item.Summary));

            var root = Assert.Single(tree.Roots);
            Assert.Equal("Issue", root.Group.Label);
            Assert.Equal("x|y", string.Join("|", root.Children.Select(x => x.Group.Value)));
            Assert.Equal("A", Keys(root.Children[0].Children));
        }

        /// <summary>
        /// A group row is no parent of the next level: the next level expands below the objects
        /// inside the groups.
        /// </summary>
        [Fact]
        public void GroupRows_AreNoParentsOfTheNextLevel()
        {
            var a = Obj("A", summary: "x");
            var b = Obj("B", parent: a, summary: "y");

            var tree = Build(Path(Group("status"), Level(ObjectHierarchyRule.RuleKey)), [], [a, b], groupValue: BySummary);

            var x = Assert.Single(tree.Roots, r => r.Group.Value == "x");
            Assert.Equal("A", Keys(x.Children));
            Assert.Equal("B", Keys(x.Children[0].Children));
        }

        /// <summary>
        /// A group keeps its id from one build to the next, so the table keeps it expanded.
        /// </summary>
        [Fact]
        public void GroupIds_AreStable()
        {
            var a = Obj("A", summary: "x");

            var first = Build(Path(Group("status")), [], [a], groupValue: BySummary);
            var second = Build(Path(Group("status")), [], [a], groupValue: BySummary);

            Assert.Equal(first.Roots[0].Id, second.Roots[0].Id);
            Assert.NotEqual(Guid.Empty, first.Roots[0].Id);
        }

        /// <summary>
        /// A path of several folders shows a row per folder, in the order of the path, each
        /// holding its own tree; the same object may appear in more than one.
        /// </summary>
        [Fact]
        public void Folders_ShowARowEach_InTheirOrder()
        {
            var a = Obj("A", summary: "x");
            var b = Obj("B", parent: a, summary: "y");
            var path = new HierarchyPathDefinition
            {
                Folders =
                [
                    new HierarchyPathFolder { Name = "Tree", Levels = [Deep(ObjectHierarchyRule.RuleKey)] },
                    new HierarchyPathFolder { Name = "By value", Levels = [Group("status")] }
                ]
            };

            var tree = Build(path, [], [a, b], groupValue: BySummary);

            Assert.Equal("Tree|By value", string.Join("|", tree.Roots.Select(x => x.Folder.Name)));
            Assert.Equal("A", Keys(tree.Roots[0].Children));
            Assert.Equal("B", Keys(tree.Roots[0].Children[0].Children));
            Assert.Equal(2, tree.Roots[0].Children[0].Children[0].Depth);
            Assert.Equal("x|y", string.Join("|", tree.Roots[1].Children.Select(x => x.Group.Value)));
        }

        /// <summary>
        /// A folder that holds nothing is left out, and a match no folder places is added at the
        /// end, outside the folders.
        /// </summary>
        [Fact]
        public void Folders_LeaveOutTheEmpty_AndAppendWhatNoneReaches()
        {
            var a = Obj("A");
            var b = Obj("B");
            var path = new HierarchyPathDefinition
            {
                Folders =
                [
                    new HierarchyPathFolder { Name = "Chains", Levels = [new HierarchyPathLevel { Rules = [new HierarchyPathRule { Key = ObjectLinkRule.RuleKey }] }] },
                    new HierarchyPathFolder { Name = "Filtered", Levels = [Level(ObjectHierarchyRule.RuleKey)], Wql = "Summary = \"nothing\"" }
                ]
            };

            CoreHubFixture.Initialize(nameof(Folders_LeaveOutTheEmpty_AndAppendWhatNoneReaches));

            var tree = Build(path, [], [a, b], relations: [Link(a, b)]);

            Assert.Equal("Chains", tree.Roots[0].Folder.Name);
            Assert.Equal("A", Keys(tree.Roots[0].Children));
            Assert.DoesNotContain(tree.Roots, x => x.IsFolder && x.Folder.Name == "Filtered");
        }

        /// <summary>
        /// A level of groups alone below a level of groups subdivides its groups, and a level
        /// nesting sub-objects after them hangs the sub-objects below their parent rather than
        /// grouping them a second time.
        /// </summary>
        [Fact]
        public void GroupsBelowGroups_Subdivide_AndSubObjectsFollowTheirParent()
        {
            var a = Obj("A");
            var b = Obj("B");
            var c = Obj("C");
            var d = Obj("D", parent: a);
            var values = new Dictionary<(string, string), string>
            {
                [("A", "memory")] = "8", [("A", "cpu")] = "x",
                [("B", "memory")] = "8", [("B", "cpu")] = "y",
                [("C", "memory")] = "16", [("C", "cpu")] = "x",
                [("D", "memory")] = "16", [("D", "cpu")] = "y"
            };

            (string, string) Read(string field, ObjectEntity item)
            {
                var value = values.GetValueOrDefault((item.Key, field));

                return (value, value);
            }

            var tree = Build(Path(Group("memory"), Group("cpu"), Level(ObjectHierarchyRule.RuleKey)), [], [a, b, c, d], groupValue: Read);

            Assert.Equal("16|8", string.Join("|", tree.Roots.Select(x => x.Group.Value)));
            var eight = tree.Roots[1];
            Assert.Equal("x|y", string.Join("|", eight.Children.Select(x => x.Group.Value)));
            Assert.Equal("A", Keys(eight.Children[0].Children));
            Assert.Equal("D", Keys(eight.Children[0].Children[0].Children));
            Assert.Equal(3, eight.Children[0].Children[0].Children[0].Depth);
            Assert.Equal("x", Assert.Single(tree.Roots[0].Children).Group.Value);
            Assert.Equal("C", Keys(tree.Roots[0].Children[0].Children));
        }

        /// <summary>
        /// A path of one folder shows its tree without a folder row.
        /// </summary>
        [Fact]
        public void OneFolder_ShowsNoFolderRow()
        {
            var a = Obj("A");
            var path = new HierarchyPathDefinition { Folders = [new HierarchyPathFolder { Name = "Only", Levels = [Level(ObjectHierarchyRule.RuleKey)] }] };

            var tree = Build(path, [], [a]);

            Assert.False(Assert.Single(tree.Roots).IsFolder);
        }

        /// <summary>
        /// A document written before folders existed - levels at the top or the bare list of
        /// levels - is read as one folder and written with folders.
        /// </summary>
        [Fact]
        public void FormerDocuments_AreReadAsOneFolder()
        {
            var former = HierarchyPathDefinition.Parse("{\"levels\":[{\"rules\":[{\"key\":\"objecthierarchy\"}]}]}");
            var bare = HierarchyPathDefinition.Parse("[{\"rules\":[{\"key\":\"classstructure\"}]}]");

            Assert.Equal("objecthierarchy", Assert.Single(Assert.Single(Assert.Single(former.Folders).Levels).Rules).Key);
            Assert.Equal("classstructure", Assert.Single(Assert.Single(Assert.Single(bare.Folders).Levels).Rules).Key);
            Assert.Contains("\"folders\"", former.ToJson());

            // the filters levels once carried become the one filter of the folder
            var filtered = HierarchyPathDefinition.Parse("{\"levels\":[{\"rules\":[{\"key\":\"classstructure\"}],\"wql\":\"Name ~ \\\"a\\\"\"},{\"rules\":[{\"key\":\"objecthierarchy\"}],\"wql\":\"Summary ~ \\\"b\\\"\"}]}");

            Assert.Equal("(Name ~ \"a\") and (Summary ~ \"b\")", Assert.Single(filtered.Folders).Wql);
            Assert.DoesNotContain("\"wql\":\"Name", filtered.ToJson());
            Assert.DoesNotContain("\"levels\":[{\"rules\":[{\"key\":\"objecthierarchy\"}]}]}", former.ToJson().Replace("\"folders\":[{", string.Empty));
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
            IEnumerable<ObjectEntity> readable = null,
            Func<string, ObjectEntity, (string Value, string Label)> groupValue = null
        )
        {
            var tree = HierarchyPathBuilder.Build
            (
                path,
                Context(classes, population, relations, readable, groupValue: groupValue),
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
            int budget = HierarchyBuildContext.DefaultBudget,
            Func<string, ObjectEntity, (string Value, string Label)> groupValue = null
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
                budget,
                groupValue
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
        /// Returns a path unfolding chains of outgoing <c>blocks</c> links.
        /// </summary>
        private static HierarchyPathDefinition BlockingChains()
        {
            return Path(new HierarchyPathLevel
            {
                Rules = [new HierarchyPathRule { Key = ObjectLinkRule.RuleKey, RelationTypes = ["blocks"], Direction = HierarchyPathRule.Outgoing, Recursive = true }]
            });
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
            return HierarchyPathDefinition.Of(levels);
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
        /// Gives the only folder of a path a filter.
        /// </summary>
        private static HierarchyPathDefinition Filtered(HierarchyPathDefinition path, string wql)
        {
            path.Folders[0].Wql = wql;

            return path;
        }

        /// <summary>
        /// Creates a level of a group by a column.
        /// </summary>
        private static HierarchyPathLevel Group(string field)
        {
            return new HierarchyPathLevel { Rules = [new HierarchyPathRule { Key = HierarchyPathRule.GroupKey, Field = field }] };
        }

        /// <summary>
        /// Reads the summary of an object as its value in every column.
        /// </summary>
        private static (string Value, string Label) BySummary(string field, ObjectEntity item)
        {
            return (item.Summary, item.Summary);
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
