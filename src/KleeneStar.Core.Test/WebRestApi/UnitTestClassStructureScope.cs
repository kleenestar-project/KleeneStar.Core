using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebUri;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.Test.WebRestApi
{
    /// <summary>
    /// Verifies inherited definitions and local filters in class structure tables.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestClassStructureScope
    {
        /// <summary>
        /// Verifies that reference targets use the current workspace or follow the stored WQL across workspaces.
        /// </summary>
        /// <param name="wql">The stored reference filter.</param>
        /// <param name="useCurrentWorkspace">Whether the form supplies a workspace different from the defining class.</param>
        /// <param name="expectedKeys">The keys of the offered objects in display order.</param>
        [Theory]
        [InlineData(null, false, "REF-A-1")]
        [InlineData("  ", true, "REF-B-1", "REF-B-2")]
        [InlineData("Summary ~ \"match\"", true, "REF-A-1", "REF-B-1")]
        [InlineData("Summary =", false)]
        public void ReferenceSelectionUsesWorkspaceOrStoredFilter(string wql, bool useCurrentWorkspace, params string[] expectedKeys)
        {
            // arrange
            var database = $"{nameof(ReferenceSelectionUsesWorkspaceOrStoredFilter)}-{wql}";
            CoreHubFixture.Initialize(database);
            using var db = CoreHubFixture.CreateDbContext(database);
            var first = new Workspace { Key = "REF-A", Name = "First" };
            var second = new Workspace { Key = "REF-B", Name = "Second" };
            var owner = new Class { Name = "Owner", WorkspaceId = first.Id };
            var target = new Class { Name = "Target", WorkspaceId = second.Id };
            var field = new Field { Id = Guid.NewGuid(), ClassId = owner.Id, Name = "Target", FieldType = FieldType.Reference, Wql = wql };
            db.Workspaces.AddRange(first, second);
            db.Classes.AddRange(owner, target);
            db.Fields.Add(field);
            var firstObject = new Model.Entities.Object { Id = Guid.NewGuid(), WorkspaceId = first.Id, ClassId = owner.Id, Key = "REF-A-1", Summary = "Matching first" };
            db.Objects.AddRange(
                firstObject,
                new Model.Entities.Object { Id = Guid.NewGuid(), WorkspaceId = second.Id, ClassId = target.Id, Key = "REF-B-1", Summary = "Matching second" },
                new Model.Entities.Object { Id = Guid.NewGuid(), WorkspaceId = second.Id, ClassId = target.Id, Key = "REF-B-2", Summary = "Other" });
            db.SaveChanges();
            var request = CreateRequest(null);
            request.AddParameter(new WebExpress.WebCore.WebParameter.Parameter(
                "field", field.Id.ToString(), WebExpress.WebCore.WebParameter.ParameterScope.Parameter));
            if (useCurrentWorkspace)
            {
                request.AddParameter(new WebExpress.WebCore.WebParameter.Parameter(
                    "workspace", second.Id.ToString(), WebExpress.WebCore.WebParameter.ParameterScope.Parameter));
                request.AddParameter(new WebExpress.WebCore.WebParameter.Parameter(
                    "selected", firstObject.Id.ToString(), WebExpress.WebCore.WebParameter.ParameterScope.Parameter));
            }

            // act
            var response = new global::KleeneStar.Core.WWW.Api._1_.Objects.References().Retrieve(request);

            // validation
            using var json = JsonDocument.Parse(Assert.IsType<byte[]>(response.Content));
            var keys = json.RootElement.GetProperty("items").EnumerateArray()
                .Select(item => item.GetProperty("text").GetString().Split(' ')[0]).ToArray();
            Assert.Equal(expectedKeys, keys);
        }

        /// <summary>
        /// Verifies that a cascading level combines its WQL filter with the configured source.
        /// </summary>
        /// <param name="levelSource">The hierarchy source, or null for a reference field.</param>
        [Theory]
        [InlineData(null)]
        [InlineData("children")]
        [InlineData("derivedClasses")]
        public void CascadingReferenceChecksTheSelectedPrefixAndSource(string levelSource)
        {
            // arrange
            var database = $"{nameof(CascadingReferenceChecksTheSelectedPrefixAndSource)}-{levelSource}";
            CoreHubFixture.Initialize(database);
            using var db = CoreHubFixture.CreateDbContext(database);
            var source = new Workspace { Key = "CASC-A", Name = "Locations" };
            var destination = new Workspace { Key = "CASC-B", Name = "Buildings" };
            var locationClass = new Class { Name = "Location", WorkspaceId = source.Id };
            var buildingClass = new Class
            {
                Name = "Building",
                WorkspaceId = levelSource == "children" ? source.Id : destination.Id,
                InheritedId = locationClass.Id
            };
            var specializedClass = new Class { Name = "Office", WorkspaceId = destination.Id, InheritedId = buildingClass.Id };
            var reference = new Field { ClassId = locationClass.Id, Name = "Buildings", FieldType = FieldType.Reference, State = FieldState.Active };
            var field = new Field
            {
                ClassId = locationClass.Id,
                Name = "Path",
                FieldType = FieldType.CascadingReference,
                ReferenceLevels = JsonSerializer.Serialize(new[]
                {
                    new { name = "Location", wql = "Summary = \"Main site\"", source = (string)null },
                    new { name = "Building", wql = "Summary = \"Building\"", source = levelSource ?? "reference" }
                })
            };
            var parent = new Model.Entities.Object { WorkspaceId = source.Id, ClassId = locationClass.Id, Key = "CASC-A-1", Summary = "Main site" };
            var other = new Model.Entities.Object { WorkspaceId = source.Id, ClassId = locationClass.Id, Key = "CASC-A-2", Summary = "Annex" };
            var child = new Model.Entities.Object
            {
                WorkspaceId = buildingClass.WorkspaceId, ClassId = buildingClass.Id, Key = "CASC-B-1", Summary = "Building",
                ParentId = levelSource == "derivedClasses" ? null : parent.Id
            };
            var excluded = new Model.Entities.Object { WorkspaceId = buildingClass.WorkspaceId, ClassId = buildingClass.Id, Key = "CASC-B-2", Summary = "Excluded", ParentId = parent.Id };
            var grandchild = new Model.Entities.Object { WorkspaceId = destination.Id, ClassId = specializedClass.Id, Key = "CASC-B-3", Summary = "Building", ParentId = child.Id };
            var unrelatedClass = new Model.Entities.Object { WorkspaceId = source.Id, ClassId = locationClass.Id, Key = "CASC-A-3", Summary = "Building" };
            db.Workspaces.AddRange(source, destination);
            db.Classes.AddRange(locationClass, buildingClass, specializedClass);
            db.Fields.AddRange(reference, field);
            db.Objects.AddRange(parent, other, child, excluded, grandchild, unrelatedClass);
            db.Values.Add(new Value { ObjectId = parent.Id, FieldId = reference.Id, Data = $"{excluded.Id}; {child.Id}" });
            db.SaveChanges();

            // act
            var valid = OfferedIds(parent.Id);
            var invalid = OfferedIds(other.Id);

            // validation
            Assert.Equal([child.Id], valid);
            Assert.Empty(invalid);

            /// <summary>
            /// Retrieves the second level for the selected root.
            /// </summary>
            /// <param name="selected">The selected root object.</param>
            /// <returns>The IDs of the objects offered on the second level.</returns>
            Guid[] OfferedIds(Guid selected)
            {
                var request = CreateRequest(null);
                request.AddParameter(new WebExpress.WebCore.WebParameter.Parameter(
                    "field", field.Id.ToString(), WebExpress.WebCore.WebParameter.ParameterScope.Parameter));
                request.AddParameter(new WebExpress.WebCore.WebParameter.Parameter(
                    "path", selected.ToString(), WebExpress.WebCore.WebParameter.ParameterScope.Parameter));
                var response = new global::KleeneStar.Core.WWW.Api._1_.Objects.References().Retrieve(request);
                using var json = JsonDocument.Parse(Assert.IsType<byte[]>(response.Content));
                return [.. json.RootElement.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid())];
            }
        }

        /// <summary>
        /// Ensures a stored link to a private base stops the chain before any ancestor is exposed.
        /// </summary>
        [Fact]
        public void PrivateBaseStopsStoredInheritance()
        {
            // arrange
            var root = new Class { Name = "Root", AccessModifier = AccessModifier.Public };
            var parent = new Class { Name = "Parent", InheritedId = root.Id, AccessModifier = AccessModifier.Private };
            var child = new Class { Name = "Child", InheritedId = parent.Id };
            var classes = new[] { root, parent, child }.ToDictionary(x => x.Id);

            // act
            var scope = ClassStructureScope.Resolve(child.Id, id => classes.GetValueOrDefault(id));

            // validation
            Assert.Equal(child.Id, Assert.Single(scope).Key);
        }

        /// <summary>
        /// Verifies that inheritance excludes composition parents and terminates on cycles and missing bases.
        /// </summary>
        [Fact]
        public void ResolveFollowsOnlyInheritanceAndStopsSafely()
        {
            // arrange
            var hardware = new Class { Id = Guid.NewGuid(), Name = "Hardware", IsAbstract = true, AccessModifier = AccessModifier.Public };
            var pc = new Class { Id = Guid.NewGuid(), Name = "PC", InheritedId = hardware.Id, ParentId = Guid.NewGuid(), AccessModifier = AccessModifier.Public };
            var classes = new[] { hardware, pc }.ToDictionary(x => x.Id);

            // act
            var scope = ClassStructureScope.Resolve(pc.Id, id => classes.GetValueOrDefault(id));
            hardware.InheritedId = pc.Id;
            var cyclic = ClassStructureScope.Resolve(pc.Id, id => classes.GetValueOrDefault(id));
            hardware.InheritedId = Guid.NewGuid();
            var missing = ClassStructureScope.Resolve(pc.Id, id => classes.GetValueOrDefault(id));

            // validation
            Assert.Equal(2, scope.Count);
            Assert.Contains(hardware.Id, scope.Keys);
            Assert.DoesNotContain(pc.ParentId.Value, scope.Keys);
            Assert.Equal(2, cyclic.Count);
            Assert.Equal(2, missing.Count);
            Assert.Empty(ClassStructureScope.Resolve(Guid.Empty, id => throw new InvalidOperationException()));
        }

        /// <summary>
        /// Verifies the source badge, grouping and visibility of inherited class permissions.
        /// </summary>
        /// <param name="details">Whether the caller may view workspace profiles.</param>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void InheritedPermissionsHaveReadOnlySourceBadges(bool details)
        {
            // arrange
            CoreHubFixture.Initialize(nameof(InheritedPermissionsHaveReadOnlySourceBadges));
            var request = CreateRequest(Guid.NewGuid().ToString());
            var team = new Group { Id = Guid.NewGuid(), Name = "Design & <Review>" };
            var grants = new[]
            {
                new PermissionAssignment { Group = team, GroupId = team.Id, Policy = "workspace_view_policy" },
                new PermissionAssignment { Group = team, GroupId = team.Id, Policy = "workspace_edit_policy" }
            };
            var fragment = typeof(global::KleeneStar.Core.WebFragment.Class.ClassPermissionFragment);
            var render = fragment.GetMethod("RenderInherited", BindingFlags.Static | BindingFlags.NonPublic)!;

            // act
            var html = render.Invoke(null, [request, "Inherited from A&B", grants, details, null])!.ToString()!;

            // validation
            const string badge = "<span class=\"badge rounded-pill text-bg-info\">Inherited from A&amp;B</span>";
            Assert.Contains(badge, html);
            Assert.Equal(html.IndexOf(badge, StringComparison.Ordinal), html.LastIndexOf(badge, StringComparison.Ordinal));
            Assert.DoesNotContain("<button", html);
            Assert.DoesNotContain("<input", html);
            Assert.DoesNotContain("wx-webapp-permission", html);
            if (details)
            {
                Assert.Contains("Design &amp; &lt;Review&gt;", html);
                Assert.Contains("View, Edit", html);
            }
            else
            {
                Assert.DoesNotContain("Design", html);
                Assert.DoesNotContain("View, Edit", html);
                Assert.DoesNotContain("<table", html);
            }
        }

        /// <summary>
        /// Verifies that an active owner retains the workspace badge after all group profiles are removed.
        /// </summary>
        /// <param name="details">Whether the caller may see the source of the administrator policy.</param>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void PersonalWorkspaceOwnershipHasAnIndependentBadge(bool details)
        {
            // arrange
            var database = $"{nameof(PersonalWorkspaceOwnershipHasAnIndependentBadge)}_{details}";
            CoreHubFixture.Initialize(database);
            using var db = CoreHubFixture.CreateDbContext(database);
            var owner = new Identity
            {
                Id = Guid.NewGuid(), Name = "Owner", UserName = "owner", Email = "owner@example.test",
                PasswordHash = "test", State = IdentityState.Active
            };
            db.Identities.Add(owner);
            db.SaveChanges();
            var fragment = typeof(global::KleeneStar.Core.WebFragment.Class.ClassPermissionFragment);
            var render = fragment.GetMethod("RenderInherited", BindingFlags.Static | BindingFlags.NonPublic)!;
            var request = CreateRequest(Guid.NewGuid().ToString());
            object[] arguments = [request, "Inherited from HOME", Array.Empty<PermissionAssignment>(), details, owner.Id];

            // act
            var html = render.Invoke(null, arguments)!.ToString()!;
            owner.State = IdentityState.Locked;
            db.SaveChanges();
            var inactive = render.Invoke(null, arguments);
            arguments[4] = null!;
            var ordinary = render.Invoke(null, arguments);

            // validation
            Assert.Contains("badge rounded-pill text-bg-info", html);
            Assert.Contains("Inherited from HOME", html);
            Assert.Equal(details, html.Contains("<td>Admin</td>", StringComparison.Ordinal));
            Assert.DoesNotContain("owner@example.test", html);
            Assert.DoesNotContain("<button", html);
            Assert.Null(inactive);
            Assert.Null(ordinary);
        }

        /// <summary>
        /// Verifies inherited field rows, edit buttons and combined filters through the table endpoint.
        /// </summary>
        [Fact]
        public void FieldTableShowsAncestorsAndCanHideThem()
        {
            // arrange
            const string database = nameof(FieldTableShowsAncestorsAndCanHideThem);
            CoreHubFixture.Initialize(database);
            var hardware = new Class { Id = Guid.NewGuid(), Name = "Hardware", IsAbstract = true, AccessModifier = AccessModifier.Public };
            var pc = new Class { Id = Guid.NewGuid(), Name = "PC", InheritedId = hardware.Id, AccessModifier = AccessModifier.Public };
            var laptop = new Class { Id = Guid.NewGuid(), Name = "Laptop", InheritedId = pc.Id };
            var serial = new Field { Id = Guid.NewGuid(), ClassId = hardware.Id, AccessModifier = AccessModifier.Public, Name = "Serial", State = FieldState.Active };
            using (var db = CoreHubFixture.CreateDbContext(database))
            {
                var workspace = new Workspace { Id = Guid.NewGuid(), Key = "INH", Name = "Inheritance" };
                db.Workspaces.Add(workspace);
                foreach (var item in new[] { hardware, pc, laptop })
                {
                    item.WorkspaceId = workspace.Id;
                    db.Classes.Add(item);
                }
                db.Fields.Add(serial);
                db.Fields.Add(new Field { Id = Guid.NewGuid(), ClassId = pc.Id, Name = "Memory & DIMM", AccessModifier = AccessModifier.Public, State = FieldState.Active });
                db.Fields.Add(new Field { Id = Guid.NewGuid(), ClassId = pc.Id, Name = "Old", AccessModifier = AccessModifier.Public, State = FieldState.Archived });
                db.Fields.Add(new Field { Id = Guid.NewGuid(), ClassId = laptop.Id, Name = "Battery", State = FieldState.Active });
                db.SaveChanges();
            }
            var type = typeof(global::KleeneStar.Core.WWW.Api._1_.Fields._classid_.Table);
            var table = RuntimeHelpers.GetUninitializedObject(type);
            // the fixture has no sitemap
            type.GetField("_overrideFormUri", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(table, new UriEndpoint("/field-override"));
            type.GetField("_editFormUri", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(table, new UriEndpoint("/field-edit"));
            var request = CreateRequest(pc.Id.ToString());
            var retrieve = type.GetMethod("RetrieveRows", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var filter = type.GetMethod("Filter", BindingFlags.Instance | BindingFlags.NonPublic, null,
                [typeof(IEnumerable<string>), typeof(IQuery<Field>), typeof(IRequest)], null)!;
            var columns = new[] { new RestApiTableColumn { Id = "name" }, new RestApiTableColumn { Id = "definingclass" } };
            using var context = CoreHubFixture.CreateDbContext(database);

            // act
            var active = (IQuery<Field>)filter.Invoke(table, [new[] { "qf_active" }, new Query<Field>(), request])!;
            var rows = ((IEnumerable<RestApiTableRow>)retrieve.Invoke(table, [active, context, columns, request])!).ToList();
            var local = (IQuery<Field>)filter.Invoke(table, [new[] { "qf_active", "qf_local" }, new Query<Field>(), request])!;
            var localRows = ((IEnumerable<RestApiTableRow>)retrieve.Invoke(table, [local, context, columns, request])!).ToList();
            var inherited = rows.Single(row => Equals(row.Id, serial.Id.ToString()));
            var laptopRequest = CreateRequest(laptop.Id.ToString());
            var ancestors = ((IEnumerable<RestApiTableRow>)retrieve.Invoke(table,
                [new Query<Field>(), context, columns, laptopRequest])!).ToList();

            // validation
            Assert.Equal(2, rows.Count);
            var definingClass = inherited.Cells.Last();
            Assert.True(definingClass.Html);
            var badge = Assert.IsType<string>(definingClass.Content);
            Assert.Contains("class=\"badge ", badge);
            Assert.Contains(">Hardware</span>", badge);
            var option = Assert.Single(inherited.Options);
            Assert.Equal("edit", option["command"]);
            var action = Assert.IsType<Dictionary<string, object>>(option["primaryAction"]);
            Assert.Equal("modal", action["action"]);
            Assert.Equal($"/field-override?fieldid={inherited.Id}", action["uri"]);
            var inheritedName = inherited.Cells.First();
            Assert.True(inheritedName.Html);
            var inheritedButton = Assert.IsType<string>(inheritedName.Content);
            Assert.Contains(">Serial</button>", inheritedButton);
            Assert.Contains("type=\"button\"", inheritedButton);
            Assert.Contains($"data-wx-primary-uri=\"{action["uri"]}\"", inheritedButton);
            Assert.Contains("data-wx-primary-action=\"modal\"", inheritedButton);
            Assert.DoesNotContain("href=", inheritedButton);
            var localName = Assert.Single(localRows).Cells.First();
            Assert.True(localName.Html);
            var localButton = Assert.IsType<string>(localName.Content);
            Assert.Contains("data-wx-primary-uri=\"/field-edit\"", localButton);
            Assert.Contains(">Memory &amp; DIMM</button>", localButton);
            Assert.DoesNotContain("href=", localButton);
            Assert.Equal(4, ancestors.Count);
        }

        /// <summary>
        /// Verifies that drag ordering in a derived class leaves inherited priorities unchanged.
        /// </summary>
        [Fact]
        public void PriorityOrderingChangesOnlyLocalDefinitions()
        {
            // arrange
            const string database = nameof(PriorityOrderingChangesOnlyLocalDefinitions);
            CoreHubFixture.Initialize(database);
            var baseClass = new Class { Id = Guid.NewGuid(), Name = "Hardware" };
            var derived = new Class { Id = Guid.NewGuid(), Name = "PC", InheritedId = baseClass.Id };
            var inherited = new Priority { Id = Guid.NewGuid(), ClassId = baseClass.Id, Name = "Base", Order = 7 };
            var first = new Priority { Id = Guid.NewGuid(), ClassId = derived.Id, Name = "First", Order = 0 };
            var second = new Priority { Id = Guid.NewGuid(), ClassId = derived.Id, Name = "Second", Order = 1 };
            using (var db = CoreHubFixture.CreateDbContext(database))
            {
                var workspace = new Workspace { Id = Guid.NewGuid(), Key = "ORD", Name = "Ordering" };
                db.Workspaces.Add(workspace);
                baseClass.WorkspaceId = workspace.Id;
                derived.WorkspaceId = workspace.Id;
                db.Classes.AddRange(baseClass, derived);
                db.Priorities.AddRange(inherited, first, second);
                db.SaveChanges();
            }
            var type = typeof(global::KleeneStar.Core.WWW.Api._1_.Priorities._classid_.Table);
            var table = RuntimeHelpers.GetUninitializedObject(type);

            // act
            type.GetMethod("UpdateRows", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(table,
                [new[] { second.Id.ToString(), inherited.Id.ToString(), first.Id.ToString() }, CreateRequest(derived.Id.ToString())]);

            // validation
            using var verify = CoreHubFixture.CreateDbContext(database);
            Assert.Equal(7, verify.Priorities.Single(x => x.Id == inherited.Id).Order);
            Assert.True(verify.Priorities.Single(x => x.Id == second.Id).Order
                < verify.Priorities.Single(x => x.Id == first.Id).Order);
        }

        /// <summary>
        /// Creates a request carrying the selected class route parameter.
        /// </summary>
        /// <param name="classParameter">The selected class identifier.</param>
        /// <returns>The overview request.</returns>
        private static IRequest CreateRequest(string classParameter)
        {
            var features = new FeatureCollection();
            features.Set<IHttpRequestFeature>(new HttpRequestFeature
            {
                Method = "GET",
                Protocol = "HTTP/1.1",
                Scheme = "http",
                RawTarget = "/assets/CLS",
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
                TraceIdentifier = nameof(UnitTestClassStructureScope)
            });

            var request = new WebExpress.WebCore.WebMessage.HttpContext(features, null!).Request;

            request.AddParameter(new WebExpress.WebCore.WebParameter.Parameter(
                WorkspaceKeyParameter.Key,
                "CLS",
                WebExpress.WebCore.WebParameter.ParameterScope.Url));

            if (classParameter is not null)
            {
                request.AddParameter(new WebExpress.WebCore.WebParameter.Parameter(
                    ClassIdParameter.Key,
                    classParameter,
                    WebExpress.WebCore.WebParameter.ParameterScope.Url));
            }

            return request;
        }
    }
}
