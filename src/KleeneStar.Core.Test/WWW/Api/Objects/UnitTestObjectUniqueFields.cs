using KleeneStar.Core.WebManager;
using KleeneStar.Model.Entities;
using System.Reflection;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebParameter;
using WebExpress.WebCore.WebRestApi;
using ObjectEntity = KleeneStar.Model.Entities.Object;
using ObjectsApi = global::KleeneStar.Core.WWW.Api._1_.Objects.Index;
using TransitionApi = global::KleeneStar.Core.WWW.Api._1_.Objects.Transition;
using UserFieldApi = global::KleeneStar.Core.WWW.Api._1_.UserField._objectkey_.Index;

namespace KleeneStar.Core.Test.WWW.Api.Objects
{
    /// <summary>
    /// Tests that a unique field keeps its values apart however they are written: the forms
    /// submit tags, dates and choices in another form than the one they are stored in, and the
    /// person row of an account field has an endpoint of its own.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestObjectUniqueFields
    {
        private static readonly Guid WorkspaceId = Guid.Parse("E5E5E5E5-0000-4000-8000-000000000101");
        private static readonly Guid ClassId = Guid.Parse("E5E5E5E5-0000-4000-8000-000000000102");
        private static readonly Guid FieldId = Guid.Parse("E5E5E5E5-0000-4000-8000-000000000103");
        private static readonly Guid FirstId = Guid.Parse("E5E5E5E5-0000-4000-8000-000000000104");
        private static readonly Guid SecondId = Guid.Parse("E5E5E5E5-0000-4000-8000-000000000105");

        /// <summary>
        /// Seeds a class with one unique field and two objects, the first of which has a value.
        /// </summary>
        /// <param name="database">The name of the isolated in-memory database.</param>
        /// <param name="type">The type of the field.</param>
        /// <param name="data">The stored value of the first object.</param>
        private static void Seed(string database, FieldType type, string data)
        {
            CoreHubFixture.Initialize(database);

            using var db = CoreHubFixture.CreateDbContext(database);

            db.Workspaces.Add(new Workspace { Id = WorkspaceId, Key = "UNI", Name = "Unique" });
            db.Classes.Add(new Class { Id = ClassId, Name = "Device", WorkspaceId = WorkspaceId });
            db.Fields.Add(new Field { Id = FieldId, Name = "Mark", ClassId = ClassId, FieldType = type, Cardinality = FieldCardinality.Multiple, Unique = true, State = FieldState.Active });
            db.Objects.Add(new ObjectEntity(FirstId) { Key = "UNI-1", Summary = "First", WorkspaceId = WorkspaceId, ClassId = ClassId });
            db.Objects.Add(new ObjectEntity(SecondId) { Key = "UNI-2", Summary = "Second", WorkspaceId = WorkspaceId, ClassId = ClassId });
            db.Values.Add(new Value { ObjectId = FirstId, FieldId = FieldId, Data = data });
            db.SaveChanges();
        }

        /// <summary>
        /// Calls the validation of the endpoint as the base does.
        /// </summary>
        /// <param name="existing">The addressed object, or <see langword="null"/>.</param>
        /// <param name="method">The method.</param>
        /// <param name="value">The submitted value.</param>
        /// <param name="endpoint">The endpoint; the one of the objects by default.</param>
        /// <returns><see langword="true"/> when the value is accepted.</returns>
        private static bool Accepts(Guid? existing, string method, object value, object endpoint = null)
        {
            endpoint ??= new ObjectsApi();

            var payload = new RestApiCrudFormData { ["classid"] = ClassId.ToString(), ["mark"] = value };
            var validate = endpoint.GetType().GetMethod("Validate", BindingFlags.Instance | BindingFlags.NonPublic);
            var entity = existing is { } id ? CoreHub.ObjectManager.GetObject(id) : null;

            return ((IRestApiValidationResult)validate!.Invoke(endpoint, [entity, payload, SecondFactorFixture.Post(new { }, method)])).IsValid;
        }

        /// <summary>
        /// A value somebody else has is refused in every form it can be submitted in; the object
        /// that has it stays savable, and its copy needs a value of its own.
        /// </summary>
        /// <param name="type">The type of the field.</param>
        /// <param name="stored">The stored value.</param>
        /// <param name="submitted">The same value as it may be submitted.</param>
        /// <param name="other">Another value.</param>
        [Theory]
        [InlineData(FieldType.Text, "A-17", "A-17", "A-18")]
        [InlineData(FieldType.Tag, "a,b", "a;b", "a;c")]
        [InlineData(FieldType.Tag, "a,b", "a, b", "a")]
        [InlineData(FieldType.Date, "2027-03-05T00:00:00.0000000", "2027-03-05", "2027-03-06")]
        [InlineData(FieldType.Boolean, "true", "on", "false")]
        [InlineData(FieldType.Selection, "a;b", "a,b", "a")]
        public void Value_IsTakenInEveryForm(FieldType type, string stored, string submitted, string other)
        {
            Seed($"{nameof(Value_IsTakenInEveryForm)}-{type}-{submitted}", type, stored);

            Assert.False(Accepts(null, "POST", submitted));
            Assert.False(Accepts(SecondId, "PUT", submitted));
            Assert.False(Accepts(FirstId, "POST", submitted));

            Assert.True(Accepts(FirstId, "PUT", submitted));
            Assert.True(Accepts(null, "POST", other));
            Assert.True(Accepts(SecondId, "PUT", other));
            Assert.True(Accepts(null, "POST", string.Empty));
        }

        /// <summary>
        /// The form of a transition refuses a taken value like the edit dialog, before the object
        /// moves.
        /// </summary>
        [Fact]
        public void TransitionForm_RefusesATakenValue()
        {
            Seed(nameof(TransitionForm_RefusesATakenValue), FieldType.Text, "A-17");

            Assert.False(Accepts(SecondId, "PUT", "A-17", new TransitionApi()));
            Assert.True(Accepts(SecondId, "PUT", "A-18", new TransitionApi()));
            Assert.True(Accepts(FirstId, "PUT", "A-17", new TransitionApi()));
        }

        /// <summary>
        /// An account is the same one whichever way it was stored: forms store its name, imports
        /// its id, and a rule what it was written with.
        /// </summary>
        /// <param name="stored">The stored form.</param>
        [Theory]
        [InlineData("id")]
        [InlineData("Alice Example")]
        [InlineData("alice")]
        [InlineData("alice@example.com")]
        public void Account_IsTakenInEveryForm(string stored)
        {
            var alice = Guid.NewGuid();
            var bob = Guid.NewGuid();

            Seed($"{nameof(Account_IsTakenInEveryForm)}-{stored}", FieldType.User, stored == "id" ? alice.ToString() : stored);
            CoreHub.IdentityManager.Add(new Identity { Id = alice, Name = "Alice Example", UserName = "alice", Email = "alice@example.com", PasswordHash = "$test$" });
            CoreHub.IdentityManager.Add(new Identity { Id = bob, Name = "Bob Example", UserName = "bob", Email = "bob@example.com", PasswordHash = "$test$" });

            foreach (var submitted in new[] { alice.ToString(), "Alice Example", "alice", "alice@example.com" })
            {
                Assert.False(Accepts(SecondId, "PUT", submitted));
                Assert.True(Accepts(FirstId, "PUT", submitted));
            }

            foreach (var submitted in new[] { bob.ToString(), "Bob Example", "nobody" })
            {
                Assert.True(Accepts(SecondId, "PUT", submitted));
            }

            // a writer without a form asks the same
            var second = CoreHub.ObjectManager.GetObject(SecondId);

            ObjectWrite Write(string value) => new() { Values = new Dictionary<string, string> { ["Mark"] = value } };

            Assert.Throws<ObjectWriteException>(() => ObjectWriter.Update(second, Write("alice"), CoreHub.CommitManager.GetHead(SecondId)?.Number ?? 0, bob));
            ObjectWriter.Update(second, Write("bob"), CoreHub.CommitManager.GetHead(SecondId)?.Number ?? 0, bob);
            Assert.Equal("Bob Example", CoreHub.ValueManager.GetValue(SecondId, FieldId).Data);
        }

        /// <summary>
        /// A name two active accounts share stands for neither of them: it is compared as text,
        /// and the id of one is not taken by it.
        /// </summary>
        [Fact]
        public void Account_SharedNameIsNoAccount()
        {
            var first = Guid.NewGuid();

            Seed(nameof(Account_SharedNameIsNoAccount), FieldType.User, "Max Example");
            CoreHub.IdentityManager.Add(new Identity { Id = first, Name = "Max Example", UserName = "max1", Email = "max1@example.com", PasswordHash = "$test$" });
            CoreHub.IdentityManager.Add(new Identity { Id = Guid.NewGuid(), Name = "Max Example", UserName = "max2", Email = "max2@example.com", PasswordHash = "$test$" });

            Assert.False(Accepts(SecondId, "PUT", "Max Example"));
            Assert.True(Accepts(SecondId, "PUT", first.ToString()));
            Assert.True(Accepts(SecondId, "PUT", "max1"));
        }

        /// <summary>
        /// The person row of an account field refuses an account another object names, says why,
        /// and lets the object that names it keep it.
        /// </summary>
        [Fact]
        public void PersonRow_RefusesATakenAccount()
        {
            using var fixture = new SecondFactorFixture(nameof(PersonRow_RefusesATakenAccount));
            var alice = SecondFactorFixture.Add("alice");
            var bob = SecondFactorFixture.Add("bob");

            CoreHub.WorkspaceManager.Add(new Workspace { Id = WorkspaceId, Key = "UNI", Name = "Unique" });
            CoreHub.ClassManager.Add(new Class { Id = ClassId, Name = "Employee", WorkspaceId = WorkspaceId });
            CoreHub.FieldManager.Add(new Field { Id = FieldId, Name = "Account", ClassId = ClassId, FieldType = FieldType.User, Unique = true, State = FieldState.Active });
            CoreHub.ObjectManager.Add(new ObjectEntity(FirstId) { Key = "UNI-1", Summary = "First", WorkspaceId = WorkspaceId, ClassId = ClassId });
            CoreHub.ObjectManager.Add(new ObjectEntity(SecondId) { Key = "UNI-2", Summary = "Second", WorkspaceId = WorkspaceId, ClassId = ClassId });
            fixture.Caller = bob;

            (int Status, string Message) Put(string key, Identity account)
            {
                var request = SecondFactorFixture.Post(new { userId = account.Id }, "PUT");

                request.AddParameter(new Parameter("objectkey", key, ParameterScope.Url));
                request.AddParameter(new Parameter(UserFieldApi.FieldParameter, FieldId.ToString(), ParameterScope.Parameter));

                var (status, body) = SecondFactorFixture.Read(new UserFieldApi().Update(request));

                return (status, body.TryGetProperty("message", out var message) ? message.GetString() : null);
            }

            Assert.Equal(200, Put("UNI-1", alice).Status);
            Assert.Equal((400, "kleenestar.core:field.unique.taken"), Put("UNI-2", alice));
            Assert.Null(CoreHub.ValueManager.GetValue(SecondId, FieldId));
            Assert.Equal(200, Put("UNI-1", alice).Status);
            Assert.Equal(200, Put("UNI-2", bob).Status);
            Assert.Equal("bob", CoreHub.ValueManager.GetValue(SecondId, FieldId).Data);

            // an import stored the account by its id
            var stored = CoreHub.ValueManager.GetValue(FirstId, FieldId);

            stored.Data = alice.Id.ToString();
            CoreHub.ValueManager.Update(stored);

            Assert.Equal(400, Put("UNI-2", alice).Status);
        }
    }
}
