using KleeneStar.Core.WebParameter;
using KleeneStar.Model.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using System.Reflection;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.Test.WWW.Api.Classes
{
    /// <summary>
    /// Regression tests for the workspace-scoped class selection endpoint used
    /// by template forms.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestWorkspaceClassSelection
    {
        /// <summary>
        /// Verifies that /api/1/classes/{workspacekey} is a real GET selection
        /// endpoint rather than a route-only marker.
        /// </summary>
        [Fact]
        public void Index_IsSelectionEndpoint()
        {
            Assert.True(typeof(RestApiSelection<Model.Entities.Class>).IsAssignableFrom(
                typeof(global::KleeneStar.Core.WWW.Api._1_.Classes._workspacekey_.Index)));
        }

        /// <summary>
        /// Verifies that the endpoint returns only classes belonging to the
        /// workspace identified by the route key.
        /// </summary>
        [Fact]
        public void Index_FiltersClassesByWorkspaceKey()
        {
            const string database = nameof(Index_FiltersClassesByWorkspaceKey);
            CoreHubFixture.Initialize(database);

            var dev = new Workspace { Key = "DEV", Name = "Development" };
            var ops = new Workspace { Key = "OPS", Name = "Operations" };
            var devClass = new Model.Entities.Class { Name = "Issue", WorkspaceId = dev.Id, Workspace = dev };
            var opsClass = new Model.Entities.Class { Name = "Incident", WorkspaceId = ops.Id, Workspace = ops };

            using var db = CoreHubFixture.CreateDbContext(database);
            db.Workspaces.AddRange(dev, ops);
            db.Classes.AddRange(devClass, opsClass);
            db.SaveChanges();

            var request = CreateRequest("DEV");
            var endpoint = new global::KleeneStar.Core.WWW.Api._1_.Classes._workspacekey_.Index();
            var retrieveItems = endpoint.GetType().GetMethod(
                "RetrieveItems",
                BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.NotNull(retrieveItems);

            var result = Assert.IsAssignableFrom<IEnumerable<RestApiSelectionItem>>(
                retrieveItems!.Invoke(endpoint, [new Query<Model.Entities.Class>(), db, request]));
            var items = result.ToList();

            Assert.Contains(items, x => x.Id == devClass.Id && x.Text == devClass.Name);
            Assert.DoesNotContain(items, x => x.Id == opsClass.Id);
        }

        /// <summary>
        /// Checks base class choices and effective fields across workspace boundaries.
        /// </summary>
        /// <param name="shared">Whether the workspaces share a tenant.</param>
        /// <param name="expected">The visible modifiers in alphabetical order.</param>
        [Theory]
        [InlineData(true, "Internal,Protected,Public")]
        [InlineData(false, "Public")]
        public void InheritanceRespectsTenantScope(bool shared, string expected)
        {
            // arrange
            var database = $"{nameof(InheritanceRespectsTenantScope)}_{shared}";
            CoreHubFixture.Initialize(database);
            using var db = CoreHubFixture.CreateDbContext(database);
            var tenant = new Tenant { Name = "A" };
            var source = new Workspace
            {
                Key = "BASE", Name = "Base", AccessModifier = WorkspaceAccessModifier.Public, Tenants = [tenant]
            };
            var target = new Workspace
            {
                Key = "DEV", Name = "Development", InheritedId = source.Id,
                Tenants = [shared ? tenant : new Tenant { Name = "B" }]
            };
            var bases = Enum.GetValues<AccessModifier>().Select(modifier => new Class
            {
                WorkspaceId = source.Id, Name = modifier.ToString(), AccessModifier = modifier
            }).ToList();
            var parent = bases.Single(x => x.AccessModifier == AccessModifier.Public);
            var child = new Class { Name = "Child", WorkspaceId = target.Id, InheritedId = parent.Id };
            db.Workspaces.AddRange(source, target);
            db.Classes.AddRange(bases);
            db.Classes.Add(child);
            db.Classes.Add(new Class { Name = "Closed", WorkspaceId = target.Id, AccessModifier = AccessModifier.Public, Sealed = true });
            db.Fields.AddRange(bases.Select(x => new Field { ClassId = parent.Id, Name = x.Name, AccessModifier = x.AccessModifier }));
            db.SaveChanges();
            var endpoint = new global::KleeneStar.Core.WWW.Api._1_.Classes._workspacekey_.Inherited();
            var retrieve = endpoint.GetType().GetMethod("RetrieveItems", BindingFlags.Instance | BindingFlags.NonPublic);

            // act
            var choices = (IEnumerable<RestApiSelectionItem>)retrieve.Invoke(endpoint, [new Query<Class>(), db, CreateRequest("DEV")]);
            var fields = global::KleeneStar.Core.WebManager.ClassFields.All(child.Id);

            // validation
            Assert.Equal(expected, string.Join(",", choices.Select(x => x.Text).Order()));
            Assert.Equal(expected, string.Join(",", fields.Select(x => x.Name).Order()));
        }

        /// <summary>
        /// Checks that a later tenant match does not restore a field lost at an intermediate class.
        /// </summary>
        [Fact]
        public void TenantBoundaryAppliesAtEachInheritanceStep()
        {
            // arrange
            const string database = nameof(TenantBoundaryAppliesAtEachInheritanceStep);
            CoreHubFixture.Initialize(database);
            using var db = CoreHubFixture.CreateDbContext(database);
            var tenant = new Tenant { Name = "A" };
            var root = new Workspace
            {
                Key = "ROOT", Name = "Root", AccessModifier = WorkspaceAccessModifier.Public, Tenants = [tenant]
            };
            var middle = new Workspace
            {
                Key = "MID", Name = "Middle", InheritedId = root.Id,
                AccessModifier = WorkspaceAccessModifier.Public, Tenants = [new Tenant { Name = "B" }]
            };
            var leaf = new Workspace { Key = "LEAF", Name = "Leaf", InheritedId = middle.Id, Tenants = [tenant] };
            var first = new Class { Name = "Base", WorkspaceId = root.Id, AccessModifier = AccessModifier.Public };
            var second = new Class
            {
                Name = "Middle", WorkspaceId = middle.Id, InheritedId = first.Id, AccessModifier = AccessModifier.Public
            };
            var last = new Class { Name = "Leaf", WorkspaceId = leaf.Id, InheritedId = second.Id };
            db.Workspaces.AddRange(root, middle, leaf);
            db.Classes.AddRange(first, second, last);
            db.Fields.AddRange(
                new Field { Name = "Internal", ClassId = first.Id, AccessModifier = AccessModifier.Internal },
                new Field { Name = "Public", ClassId = first.Id, AccessModifier = AccessModifier.Public });
            db.SaveChanges();

            // act
            var fields = global::KleeneStar.Core.WebManager.ClassFields.All(last.Id);

            // validation
            Assert.Equal("Public", Assert.Single(fields).Name);
        }

        /// <summary>
        /// Verifies that the parent selection skips an ancestor workspace that does not reach the
        /// workspace and goes on with the ancestors beyond it, while the base selection stops there.
        /// </summary>
        [Fact]
        public void ParentSelectionSkipsAWorkspaceTheChainCannotPass()
        {
            // arrange
            const string database = nameof(ParentSelectionSkipsAWorkspaceTheChainCannotPass);
            CoreHubFixture.Initialize(database);
            using var db = CoreHubFixture.CreateDbContext(database);
            var root = new Workspace { Key = "ROOT", Name = "Root", AccessModifier = WorkspaceAccessModifier.Public };
            var middle = new Workspace { Key = "MID", Name = "Middle", AccessModifier = WorkspaceAccessModifier.Private, InheritedId = root.Id };
            var leaf = new Workspace { Key = "LEAF", Name = "Leaf", AccessModifier = WorkspaceAccessModifier.Private, InheritedId = middle.Id };
            var request = new Class { Name = "Request", WorkspaceId = root.Id, AccessModifier = AccessModifier.Public };
            db.Workspaces.AddRange(root, middle, leaf);
            db.Classes.Add(request);
            db.SaveChanges();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var parent = new global::KleeneStar.Core.WWW.Api._1_.Classes._workspacekey_.Parent();
            var inherited = new global::KleeneStar.Core.WWW.Api._1_.Classes._workspacekey_.Inherited();

            // act
            var parents = (IEnumerable<RestApiSelectionItem>)parent.GetType().GetMethod("RetrieveItems", flags)
                .Invoke(parent, [new Query<Class>(), db, CreateRequest("LEAF")]);
            var bases = (IEnumerable<RestApiSelectionItem>)inherited.GetType().GetMethod("RetrieveItems", flags)
                .Invoke(inherited, [new Query<Class>(), db, CreateRequest("LEAF")]);

            // validation
            Assert.Contains(parents, x => x.Id == request.Id);
            Assert.DoesNotContain(bases, x => x.Id == request.Id);
        }

        /// <summary>
        /// Creates a mock request for the /api/1/classes/{workspacekey} endpoint.
        /// </summary>
        /// <param name="workspaceKey">
        /// The workspace identifier used to simulate a request context for unit testing.
        /// This allows the routing and parameter resolution logic to be exercised without
        /// requiring a real HTTP pipeline.
        /// </param>
        /// <returns>
        /// A fully constructed IRequest instance containing all relevant HTTP features
        /// needed to test the workspace class selection logic in isolation.
        /// </returns>
        private static IRequest CreateRequest(string workspaceKey)
        {
            var features = new FeatureCollection();
            features.Set<IHttpRequestFeature>(new HttpRequestFeature
            {
                Method = "GET",
                Protocol = "HTTP/1.1",
                Scheme = "http",
                RawTarget = "/kleenestar/api/1/classes/DEV",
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
                TraceIdentifier = nameof(UnitTestWorkspaceClassSelection)
            });

            var context = new WebExpress.WebCore.WebMessage.HttpContext(features, null!);
            var request = context.Request;
            request.AddParameter(new WebExpress.WebCore.WebParameter.Parameter(
                WorkspaceKeyParameter.Key,
                workspaceKey,
                WebExpress.WebCore.WebParameter.ParameterScope.Url));

            return request;
        }
    }
}
