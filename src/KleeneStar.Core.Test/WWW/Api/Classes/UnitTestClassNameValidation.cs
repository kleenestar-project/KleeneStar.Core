using KleeneStar.Model.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using System.Reflection;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebParameter;
using WebExpress.WebCore.WebRestApi;

namespace KleeneStar.Core.Test.WWW.Api.Classes
{
    /// <summary>
    /// Tests the gate on the class name: <c>/api/1/classes</c> refuses a class without a name,
    /// a class without a workspace, and a name another class of the same workspace already
    /// carries - and only of the same workspace, because two workspaces may both have an
    /// <c>Invoice</c>. The availability endpoint the dialogs ask while the name is typed is
    /// advice; this is the check every caller passes, including the ones that never open a
    /// dialog.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestClassNameValidation
    {
        private static readonly Guid FinanceId = Guid.Parse("A1A1A1A1-0000-4000-8000-000000000001");
        private static readonly Guid ProcurementId = Guid.Parse("A1A1A1A1-0000-4000-8000-000000000002");
        private static readonly Guid InvoiceId = Guid.Parse("B2B2B2B2-0000-4000-8000-000000000001");
        private static readonly Guid ContractId = Guid.Parse("B2B2B2B2-0000-4000-8000-000000000002");
        private static readonly Guid OrderId = Guid.Parse("B2B2B2B2-0000-4000-8000-000000000003");

        /// <summary>
        /// Seeds two workspaces that share a class name, the seeded shape the rule has to
        /// allow: <c>Invoice</c> in finance and in procurement, plus one class each of its own.
        /// </summary>
        /// <param name="database">The name of the isolated in-memory database.</param>
        private static void Seed(string database)
        {
            CoreHubFixture.Initialize(database);

            using var db = CoreHubFixture.CreateDbContext(database);

            db.Workspaces.AddRange(
                new Workspace { Id = FinanceId, Key = "FIN", Name = "Finance" },
                new Workspace { Id = ProcurementId, Key = "PROC", Name = "Procurement" });
            db.Classes.AddRange(
                new Model.Entities.Class { Id = InvoiceId, Name = "Invoice", WorkspaceId = FinanceId },
                new Model.Entities.Class { Id = ContractId, Name = "Contract", WorkspaceId = FinanceId },
                new Model.Entities.Class { Id = OrderId, Name = "Invoice", WorkspaceId = ProcurementId });
            db.SaveChanges();
        }

        /// <summary>
        /// Runs the endpoint's validation the way the CRUD base does before a create, a clone
        /// or an update: with the persisted class where there is one and the payload as the
        /// form parser hands it over, keys lower-cased.
        /// </summary>
        /// <param name="existing">The persisted class, or null for a create.</param>
        /// <param name="request">The request.</param>
        /// <param name="entries">The payload entries.</param>
        /// <returns>The validation result.</returns>
        private static IRestApiValidationResult Validate(Model.Entities.Class existing, IRequest request, params (string Key, object Value)[] entries)
        {
            var payload = new RestApiCrudFormData();

            foreach (var (key, value) in entries)
            {
                payload[key.ToLowerInvariant()] = value;
            }

            var endpoint = new global::KleeneStar.Core.WWW.Api._1_.Classes.Index();
            var validate = endpoint.GetType().GetMethod("Validate", BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.NotNull(validate);

            return Assert.IsAssignableFrom<IRestApiValidationResult>(validate!.Invoke(endpoint, [existing, payload, request]));
        }

        /// <summary>
        /// Reads a persisted class back, the way the CRUD base hands it to the validation.
        /// </summary>
        /// <param name="database">The name of the isolated in-memory database.</param>
        /// <param name="id">The class.</param>
        /// <returns>The class.</returns>
        private static Model.Entities.Class Load(string database, Guid id)
        {
            using var db = CoreHubFixture.CreateDbContext(database);

            return db.Classes.Single(x => x.Id == id);
        }

        /// <summary>
        /// Builds a request of the given method, optionally addressing a class through the id
        /// query parameter - which is how a clone differs from a create on the wire.
        /// </summary>
        /// <param name="method">The http method.</param>
        /// <param name="id">The addressed class, or null.</param>
        /// <returns>The request.</returns>
        private static IRequest CreateRequest(string method, Guid? id = null)
        {
            var features = new FeatureCollection();
            features.Set<IHttpRequestFeature>(new HttpRequestFeature
            {
                Method = method,
                Protocol = "HTTP/1.1",
                Scheme = "http",
                RawTarget = "/kleenestar/api/1/classes",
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
                TraceIdentifier = nameof(UnitTestClassNameValidation)
            });

            var context = new WebExpress.WebCore.WebMessage.HttpContext(features, null!);
            var request = context.Request;

            if (id.HasValue)
            {
                request.AddParameter(new Parameter(ParameterId.Key, id.Value.ToString(), ParameterScope.Parameter));
            }

            return request;
        }

        /// <summary>
        /// A create that names no workspace is refused for that reason - and for that reason
        /// alone, because a name checked against no workspace would only add a misleading
        /// second complaint.
        /// </summary>
        [Fact]
        public void Create_WithoutWorkspace_IsRefused()
        {
            Seed(nameof(Create_WithoutWorkspace_IsRefused));

            var result = Validate(null, CreateRequest("POST"), ("Name", "Purchase"), ("Kind", "issue"));

            Assert.False(result.IsValid);
            Assert.Single(result.Errors);
            Assert.Equal(nameof(Model.Entities.Class.WorkspaceId), result.Errors.Single().Field);
        }

        /// <summary>
        /// A create that leaves the name out is refused whether or not the payload mentions
        /// it: the entity's own required-check only fires for a field the payload carries.
        /// </summary>
        [Fact]
        public void Create_WithoutName_IsRefused()
        {
            Seed(nameof(Create_WithoutName_IsRefused));

            var result = Validate(null, CreateRequest("POST"), ("WorkspaceId", FinanceId.ToString()), ("Kind", "issue"));

            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, x => x.Field == nameof(Model.Entities.Class.Name));
        }

        /// <summary>
        /// A name another class of the same workspace carries is taken, whatever its case and
        /// whatever surrounds it: nothing that resolves a class by name tells the spellings
        /// apart.
        /// </summary>
        [Theory]
        [InlineData("Invoice")]
        [InlineData("invoice")]
        [InlineData("  INVOICE ")]
        public void Create_WithTakenName_IsRefused(string name)
        {
            Seed(nameof(Create_WithTakenName_IsRefused) + name.Trim().ToLowerInvariant());

            var result = Validate(null, CreateRequest("POST"), ("WorkspaceId", FinanceId.ToString()), ("Name", name));

            Assert.False(result.IsValid);
            Assert.Single(result.Errors);
            Assert.Equal(nameof(Model.Entities.Class.Name), result.Errors.Single().Field);
        }

        /// <summary>
        /// The same name in another workspace is free: the rule is per workspace, and the seeded
        /// data relies on it.
        /// </summary>
        [Fact]
        public void Create_WithNameTakenElsewhere_IsAccepted()
        {
            Seed(nameof(Create_WithNameTakenElsewhere_IsAccepted));

            var result = Validate(null, CreateRequest("POST"), ("WorkspaceId", ProcurementId.ToString()), ("Name", "Contract"));

            Assert.True(result.IsValid);
        }

        /// <summary>
        /// An update that sends the class's own name back is not a collision: the class being
        /// edited never counts against itself.
        /// </summary>
        [Fact]
        public void Update_KeepingOwnName_IsAccepted()
        {
            const string database = nameof(Update_KeepingOwnName_IsAccepted);
            Seed(database);

            var result = Validate(Load(database, InvoiceId), CreateRequest("PUT"), ("Name", "Invoice"), ("Description", "Bills"));

            Assert.True(result.IsValid);
        }

        /// <summary>
        /// An update that renames the class onto a sibling's name is refused, and one that
        /// leaves the name out is not asked about it - unmentioned means unchanged.
        /// </summary>
        [Fact]
        public void Update_RenamingOntoSibling_IsRefused()
        {
            const string database = nameof(Update_RenamingOntoSibling_IsRefused);
            Seed(database);

            var renamed = Validate(Load(database, InvoiceId), CreateRequest("PUT"), ("Name", "Contract"));
            var untouched = Validate(Load(database, InvoiceId), CreateRequest("PUT"), ("Description", "Bills"));

            Assert.False(renamed.IsValid);
            Assert.Equal(nameof(Model.Entities.Class.Name), renamed.Errors.Single().Field);
            Assert.True(untouched.IsValid);
        }

        /// <summary>
        /// Verifies that editing and cloning retain the workspace whose grants authorized the operation.
        /// </summary>
        /// <param name="method">The HTTP method used for editing or cloning.</param>
        [Theory]
        [InlineData("POST")]
        [InlineData("PUT")]
        [InlineData("PATCH")]
        public void ExistingClassKeepsItsWorkspace(string method)
        {
            // arrange
            var database = $"{nameof(ExistingClassKeepsItsWorkspace)}_{method}";
            Seed(database);
            var original = Load(database, InvoiceId);
            var request = CreateRequest(method, InvoiceId);

            // act
            var changed = Validate(original, request, ("WorkspaceId", ProcurementId.ToString()), ("Name", "Credit note"));
            var same = Validate(original, request, ("WorkspaceId", FinanceId.ToString()), ("Name", "Credit note"));
            var omitted = Validate(original, request, ("Name", "Credit note"));

            // validation
            Assert.False(changed.IsValid);
            Assert.Equal(nameof(Model.Entities.Class.WorkspaceId), Assert.Single(changed.Errors).Field);
            Assert.True(same.IsValid);
            Assert.True(omitted.IsValid);
        }

        /// <summary>
        /// A clone is a new class in the workspace of its original: it competes with every
        /// class there, its original included, and needs no workspace in its payload.
        /// </summary>
        [Fact]
        public void Clone_TakesTheWorkspaceOfTheOriginal_AndCompetesWithIt()
        {
            const string database = nameof(Clone_TakesTheWorkspaceOfTheOriginal_AndCompetesWithIt);
            Seed(database);

            var original = Load(database, InvoiceId);
            var sameName = Validate(original, CreateRequest("POST", InvoiceId), ("Name", "Invoice"));
            var freeName = Validate(original, CreateRequest("POST", InvoiceId), ("Name", "Credit note"));

            Assert.False(sameName.IsValid);
            Assert.Equal(nameof(Model.Entities.Class.Name), sameName.Errors.Single().Field);
            Assert.True(freeName.IsValid);
        }

        /// <summary>
        /// Checks that submitted base references respect class visibility and workspace ancestry.
        /// </summary>
        /// <param name="parent">The visibility of the candidate base class.</param>
        /// <param name="child">The proposed visibility of the new class.</param>
        /// <param name="valid">Whether this combination permits inheritance.</param>
        [Theory]
        [InlineData(AccessModifier.Internal, AccessModifier.Public, false)]
        [InlineData(AccessModifier.Private, AccessModifier.Private, false)]
        [InlineData(AccessModifier.Internal, AccessModifier.Protected, true)]
        [InlineData(AccessModifier.Public, AccessModifier.Internal, true)]
        public void ValidateInheritance(AccessModifier parent, AccessModifier child, bool valid)
        {
            // arrange
            var database = $"{nameof(ValidateInheritance)}_{parent}_{child}";
            Seed(database);
            using var db = CoreHubFixture.CreateDbContext(database);
            db.Classes.Single(x => x.Id == InvoiceId).AccessModifier = parent;
            db.SaveChanges();
            var request = CreateRequest("POST");

            // act
            var local = Validate(null, request, ("Name", "Copy"), ("WorkspaceId", FinanceId.ToString()),
                ("InheritedId", InvoiceId.ToString()), ("AccessModifier", child.Id().ToString()));
            var unrelated = Validate(null, request, ("Name", "Copy"), ("WorkspaceId", ProcurementId.ToString()),
                ("InheritedId", InvoiceId.ToString()), ("AccessModifier", child.Id().ToString()));

            // validation
            Assert.Equal(valid, local.IsValid);
            Assert.Equal(nameof(Class.InheritedId), Assert.Single(unrelated.Errors).Field);
        }

        /// <summary>
        /// Verifies partial edits, cycles and clone validation against the stored class chain.
        /// </summary>
        [Fact]
        public void ChangesPreserveExistingInheritance()
        {
            // arrange
            const string database = nameof(ChangesPreserveExistingInheritance);
            Seed(database);
            using var db = CoreHubFixture.CreateDbContext(database);
            var parent = db.Classes.Single(x => x.Id == InvoiceId);
            var child = db.Classes.Single(x => x.Id == ContractId);
            parent.AccessModifier = AccessModifier.Internal;
            child.AccessModifier = AccessModifier.Internal;
            child.InheritedId = parent.Id;
            db.SaveChanges();

            // act
            var narrow = Validate(parent, CreateRequest("PUT"), ("AccessModifier", "Protected"));
            var seal = Validate(parent, CreateRequest("PUT"), ("Sealed", "true"));
            var cycle = Validate(parent, CreateRequest("PUT"), ("InheritedId", child.Id.ToString()));
            var broaden = Validate(child, CreateRequest("PUT"), ("AccessModifier", "Public"));
            var clone = Validate(child, CreateRequest("POST", child.Id), ("Name", "Copy"), ("AccessModifier", "Public"));
            var detach = Validate(child, CreateRequest("PUT"), ("InheritedId", ""), ("AccessModifier", "Public"));

            // validation
            Assert.False(narrow.IsValid);
            Assert.False(seal.IsValid);
            Assert.False(cycle.IsValid);
            Assert.False(broaden.IsValid);
            Assert.False(clone.IsValid);
            Assert.True(detach.IsValid);
        }

        /// <summary>
        /// Verifies that narrowing a class is checked against a grandchild in another tenant.
        /// Tenant overlap is not transitive: the middle workspace shares a tenant with both
        /// others, which share none with each other.
        /// </summary>
        [Fact]
        public void NarrowingChecksEveryDescendant()
        {
            // arrange
            const string database = nameof(NarrowingChecksEveryDescendant);
            Seed(database);
            using var db = CoreHubFixture.CreateDbContext(database);
            var first = new Tenant { Name = "First" };
            var second = new Tenant { Name = "Second" };
            var root = new Workspace { Key = "ROOT", Name = "Root", AccessModifier = WorkspaceAccessModifier.Public, Tenants = [first] };
            var middle = new Workspace
            {
                Key = "MID", Name = "Middle", AccessModifier = WorkspaceAccessModifier.Public, InheritedId = root.Id, Tenants = [first, second]
            };
            var leaf = new Workspace
            {
                Key = "LEAF", Name = "Leaf", AccessModifier = WorkspaceAccessModifier.Public, InheritedId = middle.Id, Tenants = [second]
            };
            var asset = new Model.Entities.Class { Name = "Asset", WorkspaceId = root.Id, AccessModifier = AccessModifier.Public };
            var hardware = new Model.Entities.Class
            {
                Name = "Hardware", WorkspaceId = middle.Id, InheritedId = asset.Id, AccessModifier = AccessModifier.Protected
            };
            var laptop = new Model.Entities.Class
            {
                Name = "Laptop", WorkspaceId = leaf.Id, InheritedId = hardware.Id, AccessModifier = AccessModifier.Protected
            };
            db.Workspaces.AddRange(root, middle, leaf);
            db.Classes.AddRange(asset, hardware, laptop);
            db.SaveChanges();

            // act
            var narrow = Validate(asset, CreateRequest("PUT"), ("AccessModifier", AccessModifier.Protected.Id().ToString()));
            var unchanged = Validate(asset, CreateRequest("PUT"), ("Name", "Equipment"));

            // validation
            var error = Assert.Single(narrow.Errors);
            Assert.Equal(nameof(Model.Entities.Class.AccessModifier), error.Field);
            Assert.Contains("class.derived.validation.conflict", error.Message);
            Assert.True(unchanged.IsValid);
        }

        /// <summary>
        /// Verifies that an edit keeping the base is not refused over a stored chain that no
        /// longer resolves, while choosing such a base again is refused with its reason.
        /// </summary>
        [Fact]
        public void EditKeepingTheBaseIgnoresTheStoredChain()
        {
            // arrange
            const string database = nameof(EditKeepingTheBaseIgnoresTheStoredChain);
            Seed(database);
            using var db = CoreHubFixture.CreateDbContext(database);
            db.Classes.Single(x => x.Id == InvoiceId).AccessModifier = AccessModifier.Private;
            db.Classes.Single(x => x.Id == ContractId).InheritedId = InvoiceId;
            db.SaveChanges();
            var contract = Load(database, ContractId);

            // act
            var rename = Validate(contract, CreateRequest("PUT"), ("Name", "Agreement"), ("InheritedId", InvoiceId.ToString()));
            var modifier = Validate(contract, CreateRequest("PUT"), ("AccessModifier", AccessModifier.Protected.Id().ToString()));
            var create = Validate(null, CreateRequest("POST"), ("Name", "Copy"), ("WorkspaceId", FinanceId.ToString()),
                ("InheritedId", InvoiceId.ToString()), ("AccessModifier", AccessModifier.Private.Id().ToString()));

            // validation
            Assert.True(rename.IsValid);
            Assert.True(modifier.IsValid);
            var error = Assert.Single(create.Errors);
            Assert.Equal(nameof(Model.Entities.Class.InheritedId), error.Field);
            Assert.Contains("class.inherited.validation.private", error.Message);
        }

        /// <summary>
        /// Verifies that an empty modifier below a less visible base takes the base's modifier,
        /// while an explicit broader one is refused at the modifier.
        /// </summary>
        [Fact]
        public void EmptyModifierTakesTheBaseModifier()
        {
            // arrange
            const string database = nameof(EmptyModifierTakesTheBaseModifier);
            Seed(database);
            using var db = CoreHubFixture.CreateDbContext(database);
            db.Classes.Single(x => x.Id == InvoiceId).AccessModifier = AccessModifier.Internal;
            db.SaveChanges();

            // act
            var empty = Validate(null, CreateRequest("POST"), ("Name", "Copy"), ("WorkspaceId", FinanceId.ToString()),
                ("InheritedId", InvoiceId.ToString()), ("AccessModifier", ""));
            var broader = Validate(null, CreateRequest("POST"), ("Name", "Copy"), ("WorkspaceId", FinanceId.ToString()),
                ("InheritedId", InvoiceId.ToString()), ("AccessModifier", AccessModifier.Public.Id().ToString()));

            // validation
            Assert.True(empty.IsValid);
            Assert.Equal(nameof(Model.Entities.Class.AccessModifier), Assert.Single(broader.Errors).Field);
        }

        /// <summary>
        /// The availability check the dialogs ask answers per workspace and leaves the class
        /// being edited out of the count.
        /// </summary>
        [Fact]
        public void IsAvailable_AnswersPerWorkspace_AndExcludesTheEditedClass()
        {
            Seed(nameof(IsAvailable_AnswersPerWorkspace_AndExcludesTheEditedClass));

            var unique = typeof(global::KleeneStar.Core.WWW.Api._1_.Classes._workspacekey_.UniqueName);

            Assert.False(global::KleeneStar.Core.WWW.Api._1_.Classes._workspacekey_.UniqueName.IsAvailable(FinanceId, "invoice", Guid.Empty));
            Assert.True(global::KleeneStar.Core.WWW.Api._1_.Classes._workspacekey_.UniqueName.IsAvailable(FinanceId, "Invoice", InvoiceId));
            Assert.True(global::KleeneStar.Core.WWW.Api._1_.Classes._workspacekey_.UniqueName.IsAvailable(ProcurementId, "Contract", Guid.Empty));
            Assert.False(global::KleeneStar.Core.WWW.Api._1_.Classes._workspacekey_.UniqueName.IsAvailable(FinanceId, "   ", Guid.Empty));
            Assert.Equal("exclude", global::KleeneStar.Core.WWW.Api._1_.Classes._workspacekey_.UniqueName.ExcludeParameter);
            Assert.True(typeof(RestApiUnique).IsAssignableFrom(unique));
        }
    }
}
