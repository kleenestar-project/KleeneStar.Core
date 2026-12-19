using KleeneStar.Core.WebHierarchy;
using KleeneStar.Core.WebHierarchy.Rules;
using KleeneStar.Model.Entities;

namespace KleeneStar.Core.Test.WebHierarchy
{
    /// <summary>
    /// Tests the check a hierarchy path passes before it is stored and the resolution of the path
    /// a table request names (<see cref="HierarchyPathSupport"/>).
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestHierarchyPathSupport
    {
        private static readonly Guid OwnerId = Guid.Parse("5C1D2E3F-4A5B-4C6D-8E7F-901A2B3C4D5E");
        private static readonly Guid OtherId = Guid.Parse("6D2E3F4A-5B6C-4D7E-9F80-A12B3C4D5E6F");
        internal static readonly Guid ThirdId = Guid.Parse("7E3F4A5B-6C7D-4E8F-A091-B23C4D5E6F70");
        internal static readonly Guid TeamId = Guid.Parse("8F4A5B6C-7D8E-4F90-B1A2-C34D5E6F7081");

        /// <summary>
        /// Every preset drawing a tree passes the check; the flat preset carries no levels.
        /// </summary>
        [Fact]
        public void Validate_AcceptsThePresets()
        {
            CoreHubFixture.Initialize(nameof(Validate_AcceptsThePresets));

            Assert.All(HierarchyPathPresets.All.Where(x => x.Definition is not null), x => Assert.Empty(HierarchyPathSupport.Validate("Preset", x.Definition, _ => true)));
            Assert.Null(HierarchyPathPresets.Get(HierarchyPathPresets.Flat).Definition);
        }

        /// <summary>
        /// The worked example of the documentation - folders, inheritance, sub-objects, links -
        /// passes the check.
        /// </summary>
        [Fact]
        public void Validate_AcceptsTheWorkedExample()
        {
            CoreHubFixture.Initialize(nameof(Validate_AcceptsTheWorkedExample));

            var path = Path
            (
                Level(ClassStructureRule.RuleKey),
                Level(InheritanceRule.RuleKey),
                Level(ObjectHierarchyRule.RuleKey),
                new HierarchyPathLevel { Rules = [new HierarchyPathRule { Key = ObjectLinkRule.RuleKey, RelationTypes = ["blocks"], Recursive = true }] }
            );
            path.Folders[0].Wql = "Summary ~ \"server\"";

            Assert.Empty(HierarchyPathSupport.Validate("Projects", path, _ => true));
        }

        /// <summary>
        /// A path is refused for each of the reasons the dialog names.
        /// </summary>
        [Fact]
        public void Validate_RefusesWhatCannotBeBuilt()
        {
            CoreHubFixture.Initialize(nameof(Validate_RefusesWhatCannotBeBuilt));

            var valid = Path(Level(ObjectHierarchyRule.RuleKey));

            Assert.Contains("kleenestar.core:hierarchypath.error.name", HierarchyPathSupport.Validate(" ", valid, _ => true));
            Assert.Contains("kleenestar.core:hierarchypath.error.namelength", HierarchyPathSupport.Validate(new string('x', 300), valid, _ => true));
            Assert.Contains("kleenestar.core:hierarchypath.error.nolevel", HierarchyPathSupport.Validate("P", Path(), _ => true));
            Assert.Contains("kleenestar.core:hierarchypath.error.levels", HierarchyPathSupport.Validate("P", Path([.. Enumerable.Range(0, 7).Select(_ => Level(ObjectHierarchyRule.RuleKey))]), _ => true));
            Assert.Contains("kleenestar.core:hierarchypath.error.norule", HierarchyPathSupport.Validate("P", Path(Level()), _ => true));
            Assert.Contains("kleenestar.core:hierarchypath.error.unknownrule", HierarchyPathSupport.Validate("P", Path(Level("nosuchrule")), _ => true));
            Assert.Contains("kleenestar.core:hierarchypath.error.belowobjects", HierarchyPathSupport.Validate("P", Path(Level(ObjectHierarchyRule.RuleKey), Level(ClassStructureRule.RuleKey)), _ => true));
            Assert.Contains("kleenestar.core:hierarchypath.error.relationtype", HierarchyPathSupport.Validate("P", Path(new HierarchyPathLevel { Rules = [new HierarchyPathRule { Key = ObjectLinkRule.RuleKey, RelationTypes = ["nosuchtype"] }] }), _ => false));
            var broken = Path(Level(ObjectHierarchyRule.RuleKey));
            broken.Folders[0].Wql = "Summary ~ (";
            Assert.Contains("kleenestar.core:hierarchypath.error.wql", HierarchyPathSupport.Validate("P", broken, _ => true));
        }

        /// <summary>
        /// A class rule places no objects and stands alone in its level: beside a rule placing
        /// objects it is refused, in a level of its own it is kept.
        /// </summary>
        [Fact]
        public void Validate_ClassRulesStandAloneInTheirLevel()
        {
            CoreHubFixture.Initialize(nameof(Validate_ClassRulesStandAloneInTheirLevel));

            Assert.Contains("kleenestar.core:hierarchypath.error.alone",
                HierarchyPathSupport.Validate("P", Path(Level(ClassStructureRule.RuleKey, ObjectHierarchyRule.RuleKey), Level(InheritanceRule.RuleKey)), _ => true));
            Assert.Empty(HierarchyPathSupport.Validate("P", Path(Level(ClassStructureRule.RuleKey), Level(InheritanceRule.RuleKey), Level(ObjectHierarchyRule.RuleKey)), _ => true));
        }

        /// <summary>
        /// A group needs a column; with one it may stand alone in a level, which then yields
        /// objects, so a class rule below it is refused.
        /// </summary>
        [Fact]
        public void Validate_Groups()
        {
            CoreHubFixture.Initialize(nameof(Validate_Groups));

            HierarchyPathDefinition Path(params HierarchyPathLevel[] levels) => HierarchyPathDefinition.Of(levels);
            HierarchyPathLevel Level(params HierarchyPathRule[] rules) => new() { Rules = [.. rules] };

            var group = new HierarchyPathRule { Key = HierarchyPathRule.GroupKey, Field = "assignee" };

            Assert.Empty(HierarchyPathSupport.Validate("Path", Path(Level(group)), _ => true));
            Assert.Contains("kleenestar.core:hierarchypath.error.groupfield",
                HierarchyPathSupport.Validate("Path", Path(Level(new HierarchyPathRule { Key = HierarchyPathRule.GroupKey })), _ => true));
            Assert.Contains("kleenestar.core:hierarchypath.error.belowobjects",
                HierarchyPathSupport.Validate("Path", Path(Level(group), Level(new HierarchyPathRule { Key = "classstructure" })), _ => true));
        }

        /// <summary>
        /// Only combinations that show something are kept: an entry twice in a level, an entry
        /// a level above already unfolded to all depths, an entry placing no objects (a group,
        /// the class structure, the inheritance) beside any other entry and a level of groups
        /// grouping by a column its objects stand grouped by are refused; entries placing
        /// objects (links, sub-objects) share a level.
        /// </summary>
        [Fact]
        public void Validate_Combinations()
        {
            CoreHubFixture.Initialize(nameof(Validate_Combinations));

            HierarchyPathRule Rule(string key, bool recursive = false) => new() { Key = key, Recursive = recursive };
            HierarchyPathRule Group(string field) => new() { Key = HierarchyPathRule.GroupKey, Field = field };
            HierarchyPathLevel Level(params HierarchyPathRule[] rules) => new() { Rules = [.. rules] };
            IReadOnlyList<string> Check(params HierarchyPathLevel[] levels) => HierarchyPathSupport.Validate("Path", HierarchyPathDefinition.Of(levels), _ => true);

            Assert.Contains("kleenestar.core:hierarchypath.error.duplicate", Check(Level(Rule("objecthierarchy"), Rule("objecthierarchy"))));
            Assert.Contains("kleenestar.core:hierarchypath.error.duplicate", Check(Level(Group("a"), Group("a"))));
            Assert.Contains("kleenestar.core:hierarchypath.error.alone", Check(Level(Group("a"), Group("b"))));
            Assert.Empty(Check(Level(Group("a")), Level(Group("b"))));

            Assert.Contains("kleenestar.core:hierarchypath.error.exhausted", Check(Level(Rule("objecthierarchy", true)), Level(Rule("objecthierarchy"))));
            Assert.Contains("kleenestar.core:hierarchypath.error.exhausted", Check(Level(Rule("objecthierarchy", true)), Level(Group("a")), Level(Rule("objecthierarchy"))));
            Assert.DoesNotContain("kleenestar.core:hierarchypath.error.exhausted", Check(Level(Rule("objecthierarchy", true)), Level(Rule("objectlink")), Level(Rule("objecthierarchy"))));
            Assert.Empty(Check(Level(Rule("objecthierarchy")), Level(Rule("objecthierarchy"))));

            Assert.Contains("kleenestar.core:hierarchypath.error.alone", Check(Level(Rule("classstructure"), Group("a"))));
            Assert.Contains("kleenestar.core:hierarchypath.error.alone", Check(Level(Rule("classstructure"), Rule("objecthierarchy"))));
            Assert.Contains("kleenestar.core:hierarchypath.error.alone", Check(Level(Rule("classstructure"), Rule("inheritance"))));
            Assert.Contains("kleenestar.core:hierarchypath.error.alone", Check(Level(Rule("objecthierarchy"), Group("a"))));
            Assert.Empty(Check(Level(Rule("classstructure")), Level(Group("a"))));
            Assert.Empty(Check(Level(Rule("objecthierarchy"), Rule("objectlink"))));
            Assert.Empty(Check(Level(Rule("objectlink"), new HierarchyPathRule { Key = "objectlink", Direction = HierarchyPathRule.Incoming })));

            Assert.Contains("kleenestar.core:hierarchypath.error.regroup", Check(Level(Group("a")), Level(Group("a"))));
            Assert.Contains("kleenestar.core:hierarchypath.error.regroup", Check(Level(Group("a")), Level(Group("b")), Level(Group("a"))));
            Assert.Empty(Check(Level(Group("a")), Level(Group("b")), Level(Rule("objecthierarchy"))));
            Assert.Contains("kleenestar.core:hierarchypath.error.alone", Check(Level(Group("a")), Level(Rule("objecthierarchy"), Group("a"))));
        }

        /// <summary>
        /// Several folders each need a name; a folder alone does not, since the table shows no
        /// row for it.
        /// </summary>
        [Fact]
        public void Validate_FolderNames()
        {
            CoreHubFixture.Initialize(nameof(Validate_FolderNames));

            HierarchyPathFolder Folder(string name) => new() { Name = name, Levels = [new HierarchyPathLevel { Rules = [new HierarchyPathRule { Key = "objecthierarchy" }] }] };

            Assert.Empty(HierarchyPathSupport.Validate("Path", new HierarchyPathDefinition { Folders = [Folder(null)] }, _ => true));
            Assert.Empty(HierarchyPathSupport.Validate("Path", new HierarchyPathDefinition { Folders = [Folder("A"), Folder("B")] }, _ => true));
            Assert.Contains("kleenestar.core:hierarchypath.error.foldername",
                HierarchyPathSupport.Validate("Path", new HierarchyPathDefinition { Folders = [Folder("A"), Folder(" ")] }, _ => true));
            Assert.Contains("kleenestar.core:hierarchypath.error.nolevel",
                HierarchyPathSupport.Validate("Path", new HierarchyPathDefinition { Folders = [Folder("A"), new HierarchyPathFolder { Name = "B" }] }, _ => true));
        }

        /// <summary>
        /// A preset resolves for anyone; the flat preset, no id, or an id nobody stored, is the flat list.
        /// </summary>
        [Fact]
        public void Resolve_Presets_AndNothing()
        {
            CoreHubFixture.Initialize(nameof(Resolve_Presets_AndNothing));

            Assert.NotNull(HierarchyPathSupport.Resolve(HierarchyPathPresets.ClassStructure, "issues", null));
            Assert.Null(HierarchyPathSupport.Resolve(HierarchyPathPresets.Flat, "issues", null));
            Assert.Null(HierarchyPathSupport.Resolve(null, "issues", null));
            Assert.Null(HierarchyPathSupport.Resolve("null", "issues", null));
            Assert.Null(HierarchyPathSupport.Resolve(HierarchyPath.IdPrefix + Guid.NewGuid(), "issues", null));
        }

        /// <summary>
        /// A stored path resolves for its owner, for others only once shared with them, and only in
        /// its view.
        /// </summary>
        [Fact]
        public void Resolve_StoredPath_FollowsOwnerSharingAndView()
        {
            Seed(nameof(Resolve_StoredPath_FollowsOwnerSharingAndView));

            var path = New("Mine", "issues", "WS", OwnerId);
            CoreHub.HierarchyPathManager.Add(path);

            using (CoreHub.SessionManager.BeginIdentity(OwnerId))
            {
                Assert.NotNull(HierarchyPathSupport.Resolve(path.OptionId, "issues", null));
                Assert.Null(HierarchyPathSupport.Resolve(path.OptionId, "assets", null));
            }

            using (CoreHub.SessionManager.BeginIdentity(OtherId))
            {
                Assert.Null(HierarchyPathSupport.Resolve(path.OptionId, "issues", null));
            }

            path.SharedWith = [OtherId];
            CoreHub.HierarchyPathManager.Update(path);

            using (CoreHub.SessionManager.BeginIdentity(OtherId))
            {
                Assert.NotNull(HierarchyPathSupport.Resolve(path.OptionId, "issues", null));
            }
        }

        /// <summary>
        /// A path created as a placeholder takes the base name, or the lowest free number after
        /// it, ignoring case.
        /// </summary>
        [Theory]
        [InlineData(new string[0], "New hierarchy path")]
        [InlineData(new[] { "Other" }, "New hierarchy path")]
        [InlineData(new[] { "new hierarchy path" }, "New hierarchy path 2")]
        [InlineData(new[] { "New hierarchy path", "New hierarchy path 2", "New hierarchy path 4" }, "New hierarchy path 3")]
        public void PlaceholderName_TakesTheFirstFreeName(string[] taken, string expected)
        {
            Assert.Equal(expected, HierarchyPathSupport.PlaceholderName("New hierarchy path", taken));
        }

        /// <summary>
        /// The recipients a dialog posts keep existing accounts and groups once each and drop the
        /// owner, the empty id and ids nobody answers to.
        /// </summary>
        [Fact]
        public void Recipients_KeepsKnownAccountsAndGroupsOnce()
        {
            Seed(nameof(Recipients_KeepsKnownAccountsAndGroupsOnce));

            var recipients = HierarchyPathSupport.Recipients(
                [OtherId, OwnerId, Guid.Empty, Guid.NewGuid(), TeamId, OtherId, Group.AuthenticatedId],
                OwnerId);

            Assert.Equal([OtherId, TeamId, Group.AuthenticatedId], recipients);
        }

        /// <summary>
        /// Somebody signed in stands for the account, the signed-in users, the anonymous group and
        /// the groups the account belongs to; nobody signed in for the anonymous group only.
        /// </summary>
        [Fact]
        public void Principals_NameTheAccountAndItsGroups()
        {
            Seed(nameof(Principals_NameTheAccountAndItsGroups));

            var member = HierarchyPathSupport.Principals(OtherId);

            Assert.Contains(OtherId, member);
            Assert.Contains(TeamId, member);
            Assert.Contains(Group.AuthenticatedId, member);
            Assert.DoesNotContain(TeamId, HierarchyPathSupport.Principals(OwnerId));
            Assert.Equal([Group.AnonymousId], HierarchyPathSupport.Principals(Guid.Empty));
        }

        /// <summary>
        /// Verifies that disabling a group ends its shares while a direct share still applies.
        /// </summary>
        [Fact]
        public void DisabledGroupStopsSharingPaths()
        {
            // arrange
            const string database = nameof(DisabledGroupStopsSharingPaths);
            Seed(database);
            var team = new HierarchyPath { OwnerId = OwnerId, SharedWith = [TeamId] };
            var direct = new HierarchyPath { OwnerId = OwnerId, SharedWith = [OtherId] };
            var before = HierarchyPathSupport.Principals(OtherId);

            // act
            using var db = CoreHubFixture.CreateDbContext(database);
            db.Groups.Single(x => x.Id == TeamId).State = GroupState.Disabled;
            db.SaveChanges();
            var after = HierarchyPathSupport.Principals(OtherId);

            // validation
            Assert.True(HierarchyPathSupport.IsVisibleTo(team, OtherId, before));
            Assert.False(HierarchyPathSupport.IsVisibleTo(team, OtherId, after));
            Assert.True(HierarchyPathSupport.IsVisibleTo(direct, OtherId, after));
        }

        /// <summary>
        /// The option id of a stored path parses back; the presets and malformed ids do not.
        /// </summary>
        [Theory]
        [InlineData("hp_parent")]
        [InlineData("hp_flat")]
        [InlineData("hp_custom_")]
        [InlineData("hp_custom_not-a-guid")]
        [InlineData("")]
        [InlineData(null)]
        public void ParseOptionId_IgnoresWhatIsNotAStoredPath(string optionId)
        {
            Assert.Null(HierarchyPath.ParseOptionId(optionId));
        }

        /// <summary>
        /// Initializes the hub and seeds the identities.
        /// </summary>
        internal static void Seed(string connectionString)
        {
            CoreHubFixture.Initialize(connectionString);

            using var db = CoreHubFixture.CreateDbContext(connectionString);

            foreach (var (id, name) in new[] { (OwnerId, "Path Owner"), (OtherId, "Other User") })
            {
                if (!db.Identities.Any(x => x.Id == id))
                {
                    db.Identities.Add(new Identity
                    {
                        Id = id,
                        Name = name,
                        Email = $"{id}@kleenestar.test",
                        PasswordHash = "$seed$v1$test"
                    });
                }
            }

            db.SaveChanges();

            // a group the other account belongs to and the owner does not
            if (!db.Groups.Any(x => x.Id == TeamId))
            {
                db.Groups.Add(new Group
                {
                    Id = TeamId,
                    Name = "Path Team",
                    State = GroupState.Active,
                    GroupMemberships = [new IdentityGroupMembership { Identity = db.Identities.First(x => x.Id == OtherId) }]
                });
            }

            if (!db.Identities.Any(x => x.Id == ThirdId))
            {
                db.Identities.Add(new Identity
                {
                    Id = ThirdId,
                    Name = "Third User",
                    Email = $"{ThirdId}@kleenestar.test",
                    PasswordHash = "$seed$v1$test"
                });
            }

            db.SaveChanges();
        }

        /// <summary>
        /// Creates a stored path nesting by parent.
        /// </summary>
        internal static HierarchyPath New(string name, string viewKey, string contextKey, Guid ownerId, params Guid[] sharedWith)
        {
            var now = DateTime.UtcNow;

            return new HierarchyPath(Guid.NewGuid())
            {
                Name = name,
                ViewKey = viewKey,
                ContextKey = contextKey,
                Levels = HierarchyPathPresets.Get(HierarchyPathPresets.Parent).Definition.ToJson(),
                OwnerId = ownerId,
                SharedWith = [.. sharedWith],
                Created = now,
                Updated = now
            };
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
        /// Verifies that the edit list of a path lets its recipients change it and see it in the
        /// chip, while the view list lets them see it only; the owner may always change it.
        /// </summary>
        [Fact]
        public void SharedEditWith_EditIncludesView()
        {
            Seed(nameof(SharedEditWith_EditIncludesView));

            var edited = new HierarchyPath { OwnerId = OwnerId, SharedEditWith = [TeamId] };
            var viewed = new HierarchyPath { OwnerId = OwnerId, SharedWith = [OtherId] };

            Assert.True(HierarchyPathSupport.IsVisibleTo(edited, OtherId, HierarchyPathSupport.Principals(OtherId)));
            Assert.True(HierarchyPathSupport.IsEditableBy(edited, OtherId));
            Assert.True(HierarchyPathSupport.IsEditableBy(edited, OwnerId));
            Assert.False(HierarchyPathSupport.IsEditableBy(edited, ThirdId));
            Assert.False(HierarchyPathSupport.IsEditableBy(edited, Guid.Empty));

            Assert.True(HierarchyPathSupport.IsVisibleTo(viewed, OtherId, HierarchyPathSupport.Principals(OtherId)));
            Assert.False(HierarchyPathSupport.IsEditableBy(viewed, OtherId));
        }
    }
}
