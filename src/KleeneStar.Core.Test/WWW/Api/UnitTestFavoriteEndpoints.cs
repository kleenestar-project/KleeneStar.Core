using KleeneStar.Model.Entities;
using System;
using WebExpress.WebCore.WebMessage;

namespace KleeneStar.Core.Test.WWW.Api
{
    /// <summary>
    /// Tests the endpoints the favorite toggles of the header menus post to: nobody signed in has no favorites,
    /// a signed-in caller who names no record is refused rather than answered, and an insight favorite
    /// belongs to the identity that set it.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestFavoriteEndpoints
    {
        private static readonly Guid CallerId = Guid.Parse("A9900000-0000-4000-8000-0000000000C5");

        /// <summary>
        /// Prepares a fresh database with the caller.
        /// </summary>
        /// <param name="database">The per-test in-memory database name.</param>
        private static void Seed(string database)
        {
            CoreHubFixture.Initialize(database);

            using var db = CoreHubFixture.CreateDbContext(database);
            db.Identities.Add(new Identity { Id = CallerId, Name = "Caller", Email = "caller@kleenestar.test", PasswordHash = "$seed$v1$test" });
            db.SaveChanges();
        }

        /// <summary>
        /// Tests that the favorite endpoints refuse a caller nobody signed in as.
        /// </summary>
        [Fact]
        public void NobodySignedIn_IsForbidden()
        {
            Seed(nameof(NobodySignedIn_IsForbidden));

            Assert.IsType<ResponseForbidden>(new global::KleeneStar.Core.WWW.Api._1_.Workspaces.Favorite().Update(null));
            Assert.IsType<ResponseForbidden>(new global::KleeneStar.Core.WWW.Api._1_.SavedSearches.Favorite().Update(null));
            Assert.IsType<ResponseForbidden>(new global::KleeneStar.Core.WWW.Api._1_.Objects.Favorite().Update(null));
            Assert.IsType<ResponseForbidden>(new global::KleeneStar.Core.WWW.Api._1_.Insights.Favorite().Update(null));
        }

        /// <summary>
        /// Tests that the favorite endpoints refuse a signed-in caller who names no record.
        /// </summary>
        [Fact]
        public void WithoutRecord_IsBadRequest()
        {
            Seed(nameof(WithoutRecord_IsBadRequest));

            using (CoreHub.SessionManager.BeginIdentity(CallerId))
            {
                Assert.IsType<ResponseBadRequest>(new global::KleeneStar.Core.WWW.Api._1_.Workspaces.Favorite().Update(null));
                Assert.IsType<ResponseBadRequest>(new global::KleeneStar.Core.WWW.Api._1_.SavedSearches.Favorite().Update(null));
                Assert.IsType<ResponseBadRequest>(new global::KleeneStar.Core.WWW.Api._1_.Objects.Favorite().Update(null));
                Assert.IsType<ResponseBadRequest>(new global::KleeneStar.Core.WWW.Api._1_.Insights.Favorite().Update(null));
            }
        }

        /// <summary>
        /// Tests that an insight favorite is stored per identity, taken away again, and refused for
        /// nobody and for an insight that does not exist.
        /// </summary>
        [Fact]
        public void InsightFavorite_IsPersonal()
        {
            Seed(nameof(InsightFavorite_IsPersonal));

            var insight = new Insight(Guid.NewGuid()) { Name = "Favorite", Created = DateTime.UtcNow, Updated = DateTime.UtcNow };
            CoreHub.InsightManager.Add(insight);

            Assert.True(CoreHub.InsightManager.SetFavorite(CallerId, insight.Id, true));
            Assert.Contains(insight.Id, CoreHub.InsightManager.GetFavoriteInsightIds(CallerId));
            Assert.Empty(CoreHub.InsightManager.GetFavoriteInsightIds(Guid.NewGuid()));

            Assert.True(CoreHub.InsightManager.SetFavorite(CallerId, insight.Id, false));
            Assert.Empty(CoreHub.InsightManager.GetFavoriteInsightIds(CallerId));

            Assert.False(CoreHub.InsightManager.SetFavorite(Guid.Empty, insight.Id, true));
            Assert.False(CoreHub.InsightManager.SetFavorite(CallerId, Guid.NewGuid(), true));
        }
    }
}
