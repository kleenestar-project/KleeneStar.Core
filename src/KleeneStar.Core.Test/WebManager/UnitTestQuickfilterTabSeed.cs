using KleeneStar.Core.WebSeed;
using KleeneStar.Model.Entities;
using System;
using System.Linq;

namespace KleeneStar.Core.Test.WebManager
{
    /// <summary>
    /// Provides unit tests for <see cref="QuickfilterTabSeed"/>, which hands every tab a copy of the
    /// quickfilters its views used to share.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestQuickfilterTabSeed
    {
        private static readonly Guid OwnerId = Guid.Parse("5E6F7081-92A3-44B5-C6D7-E8F901234567");
        private static readonly Guid WorkspaceId = Guid.Parse("6F708192-A3B4-45C6-D7E8-F90123456789");
        private static readonly Guid InsightId = Guid.Parse("708192A3-B4C5-46D7-E8F9-0123456789AB");
        private static readonly Guid TableTab = Guid.Parse("8192A3B4-C5D6-47E8-F901-23456789ABCD");
        private static readonly Guid KanbanTab = Guid.Parse("92A3B4C5-D6E7-48F9-0123-456789ABCDEF");
        private static readonly Guid ScrumTab = Guid.Parse("A3B4C5D6-E7F8-4901-2345-6789ABCDEF01");
        private static readonly Guid AssetTab = Guid.Parse("B4C5D6E7-F809-4A12-3456-789ABCDEF012");
        private static readonly Guid ObjectsTab = Guid.Parse("C5D6E7F8-091A-4B23-4567-89ABCDEF0123");
        private static readonly Guid ReportsTab = Guid.Parse("D6E7F809-1A2B-4C34-5678-9ABCDEF01234");

        /// <summary>
        /// Seeds one workspace with issue and asset tabs, one insight with an objects and a reports
        /// tab, and quickfilters stored the old way, once per overview.
        /// </summary>
        /// <param name="database">The per-test in-memory database name.</param>
        /// <returns>The database context.</returns>
        private static Model.KleeneStarDbContext Seed(string database)
        {
            CoreHubFixture.Initialize(database);

            var db = CoreHubFixture.CreateDbContext(database);
            var now = DateTime.UtcNow;

            db.Workspaces.Add(new Workspace { Id = WorkspaceId, Key = "DEV", Name = "Development" });

            ObjectView View(Guid id, string kind, ObjectViewType type) => new()
            {
                Id = id,
                Name = type.ToString(),
                Kind = kind,
                ViewType = type,
                State = ObjectViewState.Active,
                WorkspaceId = WorkspaceId,
                Created = now,
                Updated = now
            };

            db.ObjectViews.AddRange(
                View(TableTab, ObjectKind.Issue, ObjectViewType.Table),
                View(KanbanTab, ObjectKind.Issue, ObjectViewType.Kanban),
                View(ScrumTab, ObjectKind.Issue, ObjectViewType.ScrumSprint),
                View(AssetTab, ObjectKind.Asset, ObjectViewType.Table));

            InsightView Tab(Guid id, string type) => new()
            {
                Id = id,
                Name = type,
                ViewType = type,
                State = ObjectViewState.Active,
                InsightId = InsightId,
                Created = now,
                Updated = now
            };

            db.InsightViews.AddRange(Tab(ObjectsTab, InsightViewTypes.Objects), Tab(ReportsTab, InsightViewTypes.Reports));

            CustomQuickfilter Filter(string name, string viewKey, string context) => new(Guid.NewGuid())
            {
                Name = name,
                ViewKey = viewKey,
                ContextKey = context,
                Query = "Summary ~ \"x\"",
                OwnerId = OwnerId,
                Shared = true,
                Ordinal = 3,
                Created = now,
                Updated = now
            };

            db.CustomQuickfilters.AddRange(
                Filter("Issues", "issues", "DEV"),
                Filter("Assets", "assets", "DEV"),
                Filter("Insight", "insight", InsightId.ToString()),
                Filter("Orphan", "issues", "GONE"),
                Filter("Tenants", "tenants", null));

            db.SaveChanges();

            return db;
        }

        /// <summary>
        /// Verifies that a filter stored for a whole overview is copied into every tab whose bar
        /// offered it - with its settings - and removed, that the Scrum and reports tabs receive
        /// none, and that filters of other views or of an overview without tabs are kept.
        /// </summary>
        [Fact]
        public void SeedAsync_CopiesTheSharedFiltersIntoEveryTab()
        {
            using var db = Seed(nameof(SeedAsync_CopiesTheSharedFiltersIntoEveryTab));

            new QuickfilterTabSeed().SeedAsync(db).GetAwaiter().GetResult();

            var keys = db.CustomQuickfilters.Select(x => x.ViewKey).ToList().Order(StringComparer.Ordinal).ToList();

            Assert.Equal(
                new[]
                {
                    $"assets.{AssetTab:D}",
                    "insight." + ObjectsTab.ToString("D"),
                    "issues",
                    $"issues.{KanbanTab:D}",
                    $"issues.{TableTab:D}",
                    "tenants"
                }.Order(StringComparer.Ordinal),
                keys);

            var copy = db.CustomQuickfilters.Single(x => x.ViewKey == $"issues.{TableTab:D}");

            Assert.Equal("Issues", copy.Name);
            Assert.Equal("DEV", copy.ContextKey);
            Assert.Equal(OwnerId, copy.OwnerId);
            Assert.True(copy.Shared);
            Assert.Equal(3, copy.Ordinal);
            Assert.Equal("Orphan", db.CustomQuickfilters.Single(x => x.ViewKey == "issues").Name);
        }

        /// <summary>
        /// Verifies that a second run finds nothing to copy, so the seed is safe on every start.
        /// </summary>
        [Fact]
        public void SeedAsync_IsSafeToRunAgain()
        {
            using var db = Seed(nameof(SeedAsync_IsSafeToRunAgain));

            new QuickfilterTabSeed().SeedAsync(db).GetAwaiter().GetResult();
            var count = db.CustomQuickfilters.Count();

            new QuickfilterTabSeed().SeedAsync(db).GetAwaiter().GetResult();

            Assert.Equal(count, db.CustomQuickfilters.Count());
        }
    }
}
