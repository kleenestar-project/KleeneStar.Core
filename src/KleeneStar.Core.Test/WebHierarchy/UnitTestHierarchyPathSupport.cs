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
        /// Every preset passes the check.
        /// </summary>
        [Fact]
        public void Validate_AcceptsThePresets()
        {
            CoreHubFixture.Initialize(nameof(Validate_AcceptsThePresets));

            Assert.All(HierarchyPathPresets.All, x => Assert.Empty(HierarchyPathSupport.Validate("Preset", x.Definition, _ => true)));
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
                new HierarchyPathLevel { Rules = [new HierarchyPathRule { Key = ObjectHierarchyRule.RuleKey }], Wql = "Summary ~ \"server\"" },
                new HierarchyPathLevel { Rules = [new HierarchyPathRule { Key = ObjectLinkRule.RuleKey, RelationTypes = ["blocks"], Recursive = true }] }
            );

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
            Assert.Contains("kleenestar.core:hierarchypath.error.wql", HierarchyPathSupport.Validate("P", Path(new HierarchyPathLevel { Rules = [new HierarchyPathRule { Key = ObjectHierarchyRule.RuleKey }], Wql = "Summary ~ (" }), _ => true));
        }

        /// <summary>
        /// A class rule may follow a level that yields classes as well as objects.
        /// </summary>
        [Fact]
        public void Validate_AcceptsClassRulesBelowAMixedLevel()
        {
            CoreHubFixture.Initialize(nameof(Validate_AcceptsClassRulesBelowAMixedLevel));

            var path = Path(Level(ClassStructureRule.RuleKey, ObjectHierarchyRule.RuleKey), Level(InheritanceRule.RuleKey));

            Assert.Empty(HierarchyPathSupport.Validate("P", path, _ => true));
        }

        /// <summary>
        /// A preset resolves for anyone; no id, or an id nobody stored, is the flat list.
        /// </summary>
        [Fact]
        public void Resolve_Presets_AndNothing()
        {
            CoreHubFixture.Initialize(nameof(Resolve_Presets_AndNothing));

            Assert.NotNull(HierarchyPathSupport.Resolve(HierarchyPathPresets.Folders, "issues", null));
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
        /// The option id of a stored path parses back; the presets and malformed ids do not.
        /// </summary>
        [Theory]
        [InlineData("hp_parent")]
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
            return new HierarchyPathDefinition { Levels = [.. levels] };
        }

        /// <summary>
        /// Creates a level of rules without settings.
        /// </summary>
        private static HierarchyPathLevel Level(params string[] keys)
        {
            return new HierarchyPathLevel { Rules = [.. keys.Select(x => new HierarchyPathRule { Key = x })] };
        }
    }
}
