using KleeneStar.Core.Test;
using KleeneStar.Core.WebQuickfilter;
using KleeneStar.Model.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using System;
using System.Linq;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.Test.WebQuickfilter
{
    /// <summary>
    /// Provides unit tests for <see cref="CustomQuickfilterSupport"/> — the half that turns an
    /// active chip back into a condition on the query the view answers with.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestCustomQuickfilterSupport
    {
        private static readonly Guid OwnerId = Guid.Parse("3C4D5E6F-7081-4293-A4B5-C6D7E8F90123");

        private static readonly Guid OtherId = Guid.Parse("4D5E6F70-8192-43A4-B5C6-D7E8F9012345");

        /// <summary>
        /// Initializes the hub and seeds the owning identity and the tenants the filters select
        /// from.
        /// </summary>
        /// <param name="connectionString">The per-test in-memory database name.</param>
        private static void Seed(string connectionString)
        {
            CoreHubFixture.Initialize(connectionString);

            using var db = CoreHubFixture.CreateDbContext(connectionString);

            if (!db.Identities.Any(x => x.Id == OwnerId))
            {
                db.Identities.Add(new Identity
                {
                    Id = OwnerId,
                    Name = "Filter Owner",
                    Email = "owner@kleenestar.test",
                    PasswordHash = "$seed$v1$test"
                });
            }

            db.SaveChanges();
        }

        /// <summary>
        /// Stores a quickfilter carrying the given expression and returns the chip id it is offered
        /// under.
        /// </summary>
        /// <param name="query">The WQL expression.</param>
        /// <param name="viewKey">The view the filter belongs to.</param>
        /// <returns>The chip id.</returns>
        private static string Store(string query, string viewKey = "tenants", bool shared = false)
        {
            var now = DateTime.UtcNow;
            var filter = new CustomQuickfilter(Guid.NewGuid())
            {
                Name = "Stored",
                ViewKey = viewKey,
                Query = query,
                OwnerId = OwnerId,
                Shared = shared,
                Created = now,
                Updated = now
            };

            CoreHub.CustomQuickfilterManager.Add(filter);

            return filter.FilterId;
        }

        /// <summary>
        /// Builds the tenants the filters are applied to.
        /// </summary>
        /// <returns>The tenants.</returns>
        private static IQueryable<Tenant> Tenants()
        {
            return new[]
            {
                new Tenant(Guid.NewGuid()) { Name = "Acme", State = TenantState.Active },
                new Tenant(Guid.NewGuid()) { Name = "Globex", State = TenantState.Active },
                new Tenant(Guid.NewGuid()) { Name = "Initech", State = TenantState.Archived }
            }.AsQueryable();
        }

        /// <summary>
        /// Verifies that a stored expression narrows the result.
        /// </summary>
        [Fact]
        public void Apply_StoredExpression_NarrowsTheResult()
        {
            Seed(nameof(Apply_StoredExpression_NarrowsTheResult));

            var filterId = Store("Name = \"Acme\"");
            var query = CustomQuickfilterSupport.Apply([filterId], new Query<Tenant>(), "tenants");

            var result = query.Apply(Tenants()).ToList();

            Assert.Single(result);
            Assert.Equal("Acme", result[0].Name);
        }

        /// <summary>
        /// Verifies that the stored expression is composed onto the running query rather than
        /// replacing it, so it combines with what the view already narrowed.
        /// </summary>
        [Fact]
        public void Apply_ComposesOntoTheRunningQuery()
        {
            Seed(nameof(Apply_ComposesOntoTheRunningQuery));

            var filterId = Store("Name = \"Initech\"");

            // the view's own chip already restricted the query to the active tenants; Initech is
            // archived, so composing must leave nothing rather than bringing it back
            var query = new Query<Tenant>().Where(x => x.State == TenantState.Active) as IQuery<Tenant>;
            query = CustomQuickfilterSupport.Apply([filterId], query, "tenants");

            Assert.Empty(query.Apply(Tenants()).ToList());
        }

        /// <summary>
        /// Verifies that a filter belonging to another view is ignored even when its chip id is
        /// passed in, because its expression names fields this type does not have.
        /// </summary>
        [Fact]
        public void Apply_IgnoresAFilterOfAnotherView()
        {
            Seed(nameof(Apply_IgnoresAFilterOfAnotherView));

            var filterId = Store("Name = \"Acme\"", viewKey: "workspaces");
            var query = CustomQuickfilterSupport.Apply([filterId], new Query<Tenant>(), "tenants");

            Assert.Equal(3, query.Apply(Tenants()).Count());
        }

        /// <summary>
        /// Verifies that the view's own chips travel through untouched, so the switch that handles
        /// them still sees them.
        /// </summary>
        [Fact]
        public void Apply_LeavesTheViewsOwnChipsAlone()
        {
            Seed(nameof(Apply_LeavesTheViewsOwnChipsAlone));

            var query = CustomQuickfilterSupport.Apply(["qf_active"], new Query<Tenant>(), "tenants");

            Assert.Equal(3, query.Apply(Tenants()).Count());
        }

        /// <summary>
        /// Verifies that an expression that no longer parses leaves the view usable instead of
        /// taking it down.
        /// </summary>
        [Fact]
        public void Apply_SkipsAnExpressionThatNoLongerParses()
        {
            Seed(nameof(Apply_SkipsAnExpressionThatNoLongerParses));

            var filterId = Store("=== not a query ===");
            var query = CustomQuickfilterSupport.Apply([filterId], new Query<Tenant>(), "tenants");

            Assert.Equal(3, query.Apply(Tenants()).Count());
        }

        /// <summary>
        /// Verifies that a chip whose filter was deleted meanwhile is ignored.
        /// </summary>
        [Fact]
        public void Apply_IgnoresAFilterThatIsGone()
        {
            Seed(nameof(Apply_IgnoresAFilterThatIsGone));

            var filterId = CustomQuickfilter.IdPrefix + Guid.NewGuid();
            var query = CustomQuickfilterSupport.Apply([filterId], new Query<Tenant>(), "tenants");

            Assert.Equal(3, query.Apply(Tenants()).Count());
        }

        /// <summary>
        /// Verifies that a view answering from memory rather than from a query narrows the same
        /// way. The issue overview composes its rows itself, so it takes this overload.
        /// </summary>
        [Fact]
        public void Apply_OverASequence_NarrowsTheResult()
        {
            Seed(nameof(Apply_OverASequence_NarrowsTheResult));

            var filterId = Store("Name = \"Acme\"");
            var result = CustomQuickfilterSupport.Apply([filterId], Tenants().AsEnumerable(), "tenants").ToList();

            Assert.Single(result);
            Assert.Equal("Acme", result[0].Name);
        }

        /// <summary>
        /// Verifies that the sequence overload narrows what the caller already narrowed rather than
        /// starting over, mirroring the query overload.
        /// </summary>
        [Fact]
        public void Apply_OverASequence_ComposesOntoWhatWasAlreadyNarrowed()
        {
            Seed(nameof(Apply_OverASequence_ComposesOntoWhatWasAlreadyNarrowed));

            var filterId = Store("Name = \"Initech\"");
            var active = Tenants().Where(x => x.State == TenantState.Active).AsEnumerable();

            Assert.Empty(CustomQuickfilterSupport.Apply([filterId], active, "tenants").ToList());
        }

        /// <summary>
        /// Verifies that a broken expression leaves a memory-backed view usable too.
        /// </summary>
        [Fact]
        public void Apply_OverASequence_SkipsAnExpressionThatNoLongerParses()
        {
            Seed(nameof(Apply_OverASequence_SkipsAnExpressionThatNoLongerParses));

            var filterId = Store("=== not a query ===");

            Assert.Equal(3, CustomQuickfilterSupport.Apply([filterId], Tenants().AsEnumerable(), "tenants").Count());
        }

        /// <summary>
        /// Verifies that an item the stored condition cannot be asked of - a text operator on a
        /// name that is null - does not match rather than failing the whole memory-backed view.
        /// </summary>
        [Fact]
        public void Apply_OverASequence_SkipsAnItemTheConditionFailsOn()
        {
            Seed(nameof(Apply_OverASequence_SkipsAnItemTheConditionFailsOn));

            var filterId = Store("Name ~ \"Acme\"");
            var tenants = Tenants().AsEnumerable()
                .Append(new Tenant(Guid.NewGuid()) { Name = null, State = TenantState.Active });

            var result = CustomQuickfilterSupport.Apply([filterId], tenants, "tenants").ToList();

            Assert.Single(result);
            Assert.Equal("Acme", result[0].Name);
        }

        /// <summary>
        /// Creates a request whose address names the given tab as <c>v</c>.
        /// </summary>
        /// <param name="tab">The value of the tab parameter, or null for none.</param>
        /// <returns>The request.</returns>
        private static IRequest CreateRequest(string tab)
        {
            var features = new FeatureCollection();
            features.Set<IHttpRequestFeature>(new HttpRequestFeature
            {
                Method = "GET",
                Protocol = "HTTP/1.1",
                Scheme = "http",
                RawTarget = "/kleenestar/api/1/issues/DEV/quickfilter",
                QueryString = string.Empty,
                Headers = new HeaderDictionary { ["Host"] = "localhost" }
            });
            features.Set<IHttpConnectionFeature>(new HttpConnectionFeature
            {
                LocalIpAddress = System.Net.IPAddress.Loopback,
                RemoteIpAddress = System.Net.IPAddress.Loopback
            });
            features.Set<IHttpRequestIdentifierFeature>(new HttpRequestIdentifierFeature
            {
                TraceIdentifier = nameof(UnitTestCustomQuickfilterSupport)
            });

            var request = new WebExpress.WebCore.WebMessage.HttpContext(features, null!).Request;

            if (tab is not null)
            {
                request.AddParameter(new WebExpress.WebCore.WebParameter.Parameter("v", tab, WebExpress.WebCore.WebParameter.ParameterScope.Url));
            }

            return request;
        }

        /// <summary>
        /// Verifies that a request naming a tab narrows the key to that tab, and that one naming
        /// none - or something that is no tab id - keeps the key of the view.
        /// </summary>
        [Fact]
        public void TabViewKey_NarrowsTheKeyToTheTabTheRequestNames()
        {
            var tab = Guid.Parse("0F1E2D3C-4B5A-4978-8695-A4B3C2D1E0F9");

            Assert.Equal($"issues.{tab:D}", CustomQuickfilterSupport.TabViewKey("issues", CreateRequest(tab.ToString("N"))));
            Assert.Equal("issues", CustomQuickfilterSupport.TabViewKey("issues", CreateRequest(null)));
            Assert.Equal("issues", CustomQuickfilterSupport.TabViewKey("issues", CreateRequest("not-a-tab")));
            Assert.Equal("issues", CustomQuickfilterSupport.TabViewKey("issues", CreateRequest(Guid.Empty.ToString())));
            Assert.Equal("issues", CustomQuickfilterSupport.TabViewKey("issues", null));
            Assert.Equal("issues", CustomQuickfilterSupport.BaseViewKey($"issues.{tab:D}"));
            Assert.Equal("assets.list", CustomQuickfilterSupport.BaseViewKey("assets.list"));
        }

        /// <summary>
        /// Verifies that the filters of one tab are neither applied in another tab nor in the
        /// view without a tab, so every tab keeps its own.
        /// </summary>
        [Fact]
        public void Apply_TheFiltersOfOneTabStayInThatTab()
        {
            Seed(nameof(Apply_TheFiltersOfOneTabStayInThatTab));

            var first = Guid.NewGuid();
            var second = Guid.NewGuid();
            var filterId = Store("Name = \"Acme\"", $"tenants.{first:D}");

            Assert.Single(CustomQuickfilterSupport.Apply([filterId], Tenants().AsEnumerable(),
                CustomQuickfilterSupport.TabViewKey("tenants", CreateRequest(first.ToString()))));
            Assert.Equal(3, CustomQuickfilterSupport.Apply([filterId], Tenants().AsEnumerable(),
                CustomQuickfilterSupport.TabViewKey("tenants", CreateRequest(second.ToString()))).Count());
            Assert.Equal(3, CustomQuickfilterSupport.Apply([filterId], Tenants().AsEnumerable(), "tenants").Count());
        }

        /// <summary>
        /// Verifies that a private filter is read by its author only and a shared one by everybody.
        /// </summary>
        [Fact]
        public void Read_APrivateFilterIsItsAuthorsAlone()
        {
            Seed(nameof(Read_APrivateFilterIsItsAuthorsAlone));

            var privateId = Store("Name = \"Acme\"");
            var sharedId = Store("Name = \"Globex\"", shared: true);

            using (CoreHub.SessionManager.BeginIdentity(OwnerId))
            {
                Assert.NotNull(CustomQuickfilterSupport.Read(privateId, "tenants", null));
            }

            using (CoreHub.SessionManager.BeginIdentity(OtherId))
            {
                Assert.Null(CustomQuickfilterSupport.Read(privateId, "tenants", null));
                Assert.NotNull(CustomQuickfilterSupport.Read(sharedId, "tenants", null));
            }

            using (CoreHub.SessionManager.BeginIdentity(Guid.Empty))
            {
                Assert.Null(CustomQuickfilterSupport.Read(privateId, "tenants", null));
            }
        }

        /// <summary>
        /// Verifies who may change and remove a filter: its author, and for a shared filter whoever
        /// the view lets tidy up; a private filter of somebody else is never touched.
        /// </summary>
        [Fact]
        public void UpdateAndDelete_FollowAuthorAndSharing()
        {
            Seed(nameof(UpdateAndDelete_FollowAuthorAndSharing));

            var privateId = Store("Name = \"Acme\"");
            var sharedId = Store("Name = \"Globex\"", shared: true);

            using (CoreHub.SessionManager.BeginIdentity(OtherId))
            {
                var payload = new RestApiQuickfilterPayload { Id = privateId, Name = "Taken" };

                Assert.Throws<RestApiRefusal>(() => CustomQuickfilterSupport.Update(payload, "tenants", null, _ => true));
                Assert.Throws<RestApiRefusal>(() => CustomQuickfilterSupport.Delete(privateId, "tenants", null, _ => true));
                Assert.Throws<RestApiRefusal>(() => CustomQuickfilterSupport.Delete(sharedId, "tenants", null, _ => false));
                Assert.True(CustomQuickfilterSupport.Delete(sharedId, "tenants", null, _ => true));
                Assert.Throws<RestApiRefusal>(() => CustomQuickfilterSupport.Delete(sharedId, "tenants", null, _ => true));
            }

            using (CoreHub.SessionManager.BeginIdentity(OwnerId))
            {
                var payload = new RestApiQuickfilterPayload { Id = privateId, Name = "Renamed" };

                Assert.Equal("Renamed", CustomQuickfilterSupport.Update(payload, "tenants", null, _ => false)?.Name);
                Assert.True(CustomQuickfilterSupport.Delete(privateId, "tenants", null, _ => false));
            }
        }

        /// <summary>
        /// Verifies that nobody signed in defines no filter: the owner is a required reference.
        /// </summary>
        [Fact]
        public void Create_RefusesACallerWhoIsNotSignedIn()
        {
            Seed(nameof(Create_RefusesACallerWhoIsNotSignedIn));

            using (CoreHub.SessionManager.BeginIdentity(Guid.Empty))
            {
                var payload = new RestApiQuickfilterPayload { Name = "Anonymous", Criteria = "Name = \"Acme\"" };

                Assert.Throws<RestApiRefusal>(() => CustomQuickfilterSupport.Create(payload, "tenants", null, null));
            }
        }

        /// <summary>
        /// Verifies that a filter without a label or an expression is refused with a message the
        /// dialog shows, rather than answered as if the endpoint created no filters at all.
        /// </summary>
        [Fact]
        public void Create_RefusesAFilterWithoutLabelOrExpression()
        {
            Seed(nameof(Create_RefusesAFilterWithoutLabelOrExpression));

            using (CoreHub.SessionManager.BeginIdentity(OwnerId))
            {
                Assert.Throws<RestApiRefusal>(() => CustomQuickfilterSupport.Create(new RestApiQuickfilterPayload { Name = "Test", Criteria = "" }, "tenants", null, null));
                Assert.Throws<RestApiRefusal>(() => CustomQuickfilterSupport.Create(new RestApiQuickfilterPayload { Name = " ", Criteria = "Name = \"Acme\"" }, "tenants", null, null));
                Assert.NotNull(CustomQuickfilterSupport.Create(new RestApiQuickfilterPayload { Name = "Test", Criteria = "Name = \"Acme\"" }, "tenants", null, null));
            }
        }

        /// <summary>
        /// Verifies that an expression the listed type cannot evaluate is refused when it is
        /// stored or changed, instead of being stored and silently skipped on every read.
        /// </summary>
        [Fact]
        public void CreateAndUpdate_RefuseAnInvalidExpression()
        {
            Seed(nameof(CreateAndUpdate_RefuseAnInvalidExpression));

            using (CoreHub.SessionManager.BeginIdentity(OwnerId))
            {
                Assert.Throws<RestApiRefusal>(() => CustomQuickfilterSupport.Create<Tenant>(new RestApiQuickfilterPayload { Name = "Broken", Criteria = "=== not a query ===" }, "tenants", null, null));

                var created = CustomQuickfilterSupport.Create<Tenant>(new RestApiQuickfilterPayload { Name = "Valid", Criteria = "Name = \"Acme\"" }, "tenants", null, null);

                Assert.Throws<RestApiRefusal>(() => CustomQuickfilterSupport.Update<Tenant>(new RestApiQuickfilterPayload { Id = created.Id, Criteria = "=== not a query ===" }, "tenants", null, _ => false));
                Assert.Equal("Name = \"Acme\"", CustomQuickfilterSupport.Read(created.Id, "tenants", null) is { } record ? record.GetType().GetProperty("criteria")?.GetValue(record) : null);
            }
        }
    }
}
