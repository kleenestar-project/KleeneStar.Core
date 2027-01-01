using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http;
using KleeneStar.Core.WebManager;
using KleeneStar.Model.Entities;
using System.Reflection;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;
using ProfileEndpoint = global::KleeneStar.Core.WWW.Api._1_.Profile.Index;

namespace KleeneStar.Core.Test.WebManager
{
    /// <summary>
    /// Provides unit tests for <see cref="StartPagePreference"/>: the choice an account stores,
    /// when it falls back to the built-in page and what the profile endpoint accepts.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestStartPagePreference
    {
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly Guid CallerId = Guid.Parse("44440000-0000-0000-0000-000000000001");
        private static readonly Guid ActiveId = Guid.Parse("44440000-0000-0000-0000-000000000002");
        private static readonly Guid ArchivedId = Guid.Parse("44440000-0000-0000-0000-000000000003");

        /// <summary>
        /// Seeds an account, an active and an archived workspace.
        /// </summary>
        /// <param name="connectionString">The per-test in-memory database name.</param>
        private static void Seed(string connectionString)
        {
            CoreHubFixture.Initialize(connectionString);

            using var db = CoreHubFixture.CreateDbContext(connectionString);

            db.Identities.Add(new Identity { Id = CallerId, Name = "Alice", UserName = "alice", Email = "alice@example.com", PasswordHash = "x" });
            db.Workspaces.Add(new Workspace(ActiveId) { Key = "ACT", Name = "Active", Description = "" });
            db.Workspaces.Add(new Workspace(ArchivedId) { Key = "OLD", Name = "Old", Description = "", State = WorkspaceState.Archived });

            db.SaveChanges();
        }

        /// <summary>
        /// Verifies that the built-in page applies until a workspace is chosen, and again after
        /// the choice is taken back.
        /// </summary>
        [Fact]
        public void ChoiceIsStoredAndTakenBack()
        {
            // arrange
            Seed(nameof(ChoiceIsStoredAndTakenBack));
            using var acting = CoreHub.SessionManager.BeginIdentity(CallerId);

            // act
            var before = StartPagePreference.GetWorkspace(null);
            StartPagePreference.Save(CallerId, ActiveId);
            var chosen = StartPagePreference.GetWorkspace(null);
            StartPagePreference.Save(CallerId, StartPagePreference.BuiltIn);

            // validation
            Assert.Null(before);
            Assert.Equal(ActiveId, chosen?.Id);
            Assert.Equal(StartPagePreference.BuiltIn, StartPagePreference.Get(CallerId));
            Assert.Null(StartPagePreference.GetWorkspace(null));
        }

        /// <summary>
        /// Verifies that an archived or vanished workspace falls back to the built-in page.
        /// </summary>
        [Fact]
        public void UnavailableWorkspaceFallsBack()
        {
            // arrange
            Seed(nameof(UnavailableWorkspaceFallsBack));
            using var acting = CoreHub.SessionManager.BeginIdentity(CallerId);

            // act
            StartPagePreference.Save(CallerId, ArchivedId);
            var archived = StartPagePreference.GetWorkspace(null);
            StartPagePreference.Save(CallerId, Guid.NewGuid());
            var vanished = StartPagePreference.GetWorkspace(null);

            // validation
            Assert.Null(archived);
            Assert.Null(vanished);
        }

        /// <summary>
        /// Verifies that the profile endpoint stores an eligible choice and refuses another one.
        /// </summary>
        [Fact]
        public void ProfileEndpointAcceptsOnlyEligibleWorkspaces()
        {
            // arrange
            Seed(nameof(ProfileEndpointAcceptsOnlyEligibleWorkspaces));
            using var acting = CoreHub.SessionManager.BeginIdentity(CallerId);
            var endpoint = new ProfileEndpoint();
            var caller = CoreHub.IdentityManager.GetIdentity(CallerId);
            var validate = typeof(ProfileEndpoint).GetMethod("Validate", Instance, [typeof(Identity), typeof(RestApiCrudFormData), typeof(IRequest)]);
            var update = typeof(ProfileEndpoint).GetMethod("Update", Instance, [typeof(Identity), typeof(RestApiCrudFormData), typeof(IRequest)]);

            bool IsValid(Guid id)
            {
                var payload = new RestApiCrudFormData { [StartPagePreference.Field] = id.ToString() };
                return ((IRestApiValidationResult)validate.Invoke(endpoint, [caller, payload, CreateRequest()])).IsValid;
            }

            // act
            var active = IsValid(ActiveId);
            var builtIn = IsValid(StartPagePreference.BuiltIn);
            var archived = IsValid(ArchivedId);
            update.Invoke(endpoint, [caller, new RestApiCrudFormData { [StartPagePreference.Field] = ActiveId.ToString() }, null]);

            // validation
            Assert.True(active);
            Assert.True(builtIn);
            Assert.False(archived);
            Assert.Equal(ActiveId, StartPagePreference.Get(CallerId));
            Assert.Equal("Alice", CoreHub.IdentityManager.GetIdentity(CallerId).Name);
        }

        /// <summary>
        /// Creates a request with an English browser preference.
        /// </summary>
        /// <returns>The profile request.</returns>
        private static IRequest CreateRequest()
        {
            var features = new FeatureCollection();
            features.Set<IHttpRequestFeature>(new HttpRequestFeature
            {
                Method = "PATCH",
                Protocol = "HTTP/1.1",
                Scheme = "http",
                RawTarget = "/kleenestar/api/1/profile",
                QueryString = string.Empty,
                Headers = new HeaderDictionary { ["Host"] = "localhost", ["Accept-Language"] = "en" }
            });
            features.Set<IHttpConnectionFeature>(new HttpConnectionFeature
            {
                LocalIpAddress = System.Net.IPAddress.Loopback,
                RemoteIpAddress = System.Net.IPAddress.Loopback
            });
            features.Set<IHttpRequestIdentifierFeature>(new HttpRequestIdentifierFeature
            {
                TraceIdentifier = nameof(UnitTestStartPagePreference)
            });

            return new WebExpress.WebCore.WebMessage.HttpContext(features, null!).Request;
        }
    }
}
