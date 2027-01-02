using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebExpression;
using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebQuickfilter;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using WebExpress.WebApp.WebApiControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.Test.WebQuickfilter
{
    /// <summary>
    /// Tests of <see cref="ReferenceFilter"/>: a reference whose choices depend on another field,
    /// from the filter to everything that writes an object.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestReferenceFilter
    {
        private static readonly Guid WorkspaceId = Guid.Parse("3B000000-0000-0000-0000-000000000001");
        private static readonly Guid RequestId = Guid.Parse("3B000000-0000-0000-0000-000000000002");
        private static readonly Guid TypeClassId = Guid.Parse("3B000000-0000-0000-0000-000000000003");
        private static readonly Guid ModelClassId = Guid.Parse("3B000000-0000-0000-0000-000000000004");
        private static readonly Guid IdentityId = Guid.Parse("3B000000-0000-0000-0000-000000000005");

        /// <summary>
        /// What the seed created.
        /// </summary>
        private sealed record Catalog(ObjectEntity Phone, ObjectEntity Monitor, ObjectEntity Apple, ObjectEntity Dell, ObjectEntity Retired);

        /// <summary>
        /// Seeds types, models that belong to them, and a class that asks for both.
        /// </summary>
        /// <param name="database">The database.</param>
        /// <returns>The entries.</returns>
        private static Catalog Seed(string database)
        {
            CoreHubFixture.Initialize(nameof(UnitTestReferenceFilter) + database);

            using (var db = CoreHubFixture.CreateDbContext(nameof(UnitTestReferenceFilter) + database))
            {
                db.Workspaces.Add(new Workspace { Id = WorkspaceId, Key = "RF", Name = "filter" });
                db.Classes.AddRange
                (
                    new Class { Id = RequestId, Name = "Request", WorkspaceId = WorkspaceId },
                    new Class { Id = TypeClassId, Name = "Type", WorkspaceId = WorkspaceId },
                    new Class { Id = ModelClassId, Name = "Model", WorkspaceId = WorkspaceId }
                );
                db.Identities.Add(new Identity { Id = IdentityId, Name = "Erika Mustermann", UserName = "erika", Email = "erika@example.com", PasswordHash = "$test$" });
                db.SaveChanges();
            }

            Add(ModelClassId, "Device Type", FieldType.Reference, $"Class.Id = \"{TypeClassId}\"");
            Add(ModelClassId, "Price", FieldType.Number);
            Add(ModelClassId, "Orderable", FieldType.Boolean);
            Add(RequestId, "Device Type", FieldType.Reference, $"Class.Id = \"{TypeClassId}\"");
            Add(RequestId, "Device Model", FieldType.Reference, $"Class.Id = \"{ModelClassId}\" and DeviceType.Key = {{Device Type}} and Orderable = true");
            Add(RequestId, "Note", FieldType.Text);

            var phone = Create(TypeClassId, "Smartphone");
            var monitor = Create(TypeClassId, "Monitor");

            return new Catalog
            (
                phone,
                monitor,
                Create(ModelClassId, "iPhone", ("Device Type", phone.Key), ("Price", "899"), ("Orderable", "true")),
                Create(ModelClassId, "Dell", ("Device Type", monitor.Key), ("Orderable", "true")),
                Create(ModelClassId, "Nokia", ("Device Type", phone.Key), ("Orderable", "false"))
            );
        }

        private static void Add(Guid classId, string name, FieldType type, string wql = null)
        {
            CoreHub.FieldManager.Add(new Field { Id = Guid.NewGuid(), Name = name, ClassId = classId, FieldType = type, Wql = wql, State = FieldState.Active });
        }

        private static Field FieldOf(Guid classId, string name)
        {
            return ClassFields.Active(classId).Single(x => x.Name == name);
        }

        private static ObjectEntity Create(Guid classId, string summary, params (string Name, string Value)[] values)
        {
            return ObjectWriter.Create(CoreHub.ClassManager.GetClass(classId), null, new ObjectWrite { Summary = summary, Values = values.ToDictionary(x => x.Name, x => x.Value) }, IdentityId);
        }

        private static void Update(ObjectEntity @object, params (string Name, string Value)[] values)
        {
            ObjectWriter.Update(@object, new ObjectWrite { Values = values.ToDictionary(x => x.Name, x => x.Value) }, CoreHub.CommitManager.GetHeadNumber(@object.Id), IdentityId);
        }

        /// <summary>
        /// A filter names fields in braces; braces within a text in quotes are text.
        /// </summary>
        [Fact]
        public void SourceNames_ReadsBraces()
        {
            Assert.Empty(ReferenceFilter.SourceNames(null));
            Assert.Empty(ReferenceFilter.SourceNames("Summary = \"{Device Type}\""));
            Assert.Equal(["Device Type", "Note"], ReferenceFilter.SourceNames("A.Key = {Device Type} and B = { Note } and C.Key = {device type}"));
        }

        /// <summary>
        /// Without the value it depends on a reference offers nothing, with it what belongs there.
        /// </summary>
        [Fact]
        public void Allowed_FollowsTheSource()
        {
            var catalog = Seed(nameof(Allowed_FollowsTheSource));
            var model = FieldOf(RequestId, "Device Model");
            Guid[] all = [catalog.Apple.Id, catalog.Dell.Id, catalog.Retired.Id];

            Assert.Null(ReferenceFilter.Query(model, _ => null));
            Assert.Empty(ReferenceFilter.Allowed(model, all, _ => null));
            Assert.Equal([catalog.Apple.Id], ReferenceFilter.Allowed(model, all, _ => catalog.Phone.Id.ToString()));
            Assert.Equal([catalog.Dell.Id], ReferenceFilter.Allowed(model, all, _ => catalog.Monitor.Id.ToString()));
        }

        /// <summary>
        /// A name with a quote cannot end the text it stands in.
        /// </summary>
        [Fact]
        public void Bind_QuotesTheValue()
        {
            Seed(nameof(Bind_QuotesTheValue));

            var field = new Field { ClassId = RequestId, FieldType = FieldType.Reference, Wql = "Summary = {Note}" };

            Assert.Equal("Summary = \"x\"\" or Summary != \"\"\"", ReferenceFilter.Bind(field, _ => "x\" or Summary != \""));
            Assert.Empty(ReferenceFilter.Allowed(field, [CoreHub.ObjectManager.GetObjectByKey("RF-1").Id], _ => "x\" or Summary != \""));
        }

        /// <summary>
        /// What the selection does not offer is not stored, whoever writes it.
        /// </summary>
        [Fact]
        public void Writer_RefusesWhatIsNotOffered()
        {
            var catalog = Seed(nameof(Writer_RefusesWhatIsNotOffered));
            (string, string) type(ObjectEntity x) => ("Device Type", x.Key);
            (string, string) model(ObjectEntity x) => ("Device Model", x.Key);

            Assert.Throws<ObjectWriteException>(() => Create(RequestId, "no type", model(catalog.Apple)));
            Assert.Throws<ObjectWriteException>(() => Create(RequestId, "other type", type(catalog.Monitor), model(catalog.Apple)));
            Assert.Throws<ObjectWriteException>(() => Create(RequestId, "retired", type(catalog.Phone), model(catalog.Retired)));
            Assert.Throws<ObjectWriteException>(() => Create(RequestId, "no type at all", type(catalog.Apple)));

            var request = Create(RequestId, "phone", type(catalog.Phone), model(catalog.Apple));

            // another type alone leaves a model that does not belong to it
            Assert.Throws<ObjectWriteException>(() => Update(request, type(catalog.Monitor)));
            Update(request, type(catalog.Monitor), model(catalog.Dell));
            Update(request, type(catalog.Phone), ("Device Model", string.Empty));
            Update(request, model(catalog.Apple));
        }

        /// <summary>
        /// A reference stays when its target is retired, and the rest of the object can be changed.
        /// </summary>
        [Fact]
        public void Refused_LeavesWhatStoodThere()
        {
            var catalog = Seed(nameof(Refused_LeavesWhatStoodThere));
            var request = Create(RequestId, "phone", ("Device Type", catalog.Phone.Key), ("Device Model", catalog.Apple.Key));

            Update(catalog.Apple, ("Orderable", "false"));
            Update(request, ("Note", "urgent"), ("Device Type", catalog.Phone.Key), ("Device Model", catalog.Apple.Key));

            Assert.Equal("Device Model", Assert.Single(ReferenceFilter.Refused(RequestId, Guid.Empty, new Dictionary<Guid, string>
            {
                [FieldOf(RequestId, "Device Type").Id] = catalog.Phone.Id.ToString(),
                [FieldOf(RequestId, "Device Model").Id] = catalog.Apple.Id.ToString()
            })).Name);
        }

        /// <summary>
        /// A filter that could never offer anything is refused when it is stored.
        /// </summary>
        [Theory]
        [InlineData("DeviceType.Key = {Device Type} and Orderable = true", null)]
        [InlineData("Summary ~ {Note}", null)]
        [InlineData("DeviceType.Key = {Nobody}", "unknown")]
        [InlineData("DeviceType.Key = {Device Model}", "cycle")]
        [InlineData("DeviceType = {Device Type}", "key")]
        [InlineData("DeviceType.Key = {Price}", "unknown")]
        [InlineData("DeviceType.Key = = {Device Type}", "")]
        public void TryValidate_NamesWhatIsWrong(string wql, string problem)
        {
            Seed(nameof(TryValidate_NamesWhatIsWrong) + wql.GetHashCode());

            var valid = ReferenceFilter.TryValidate(RequestId, FieldOf(RequestId, "Device Model").Id, wql, out var error, out _);

            Assert.Equal(problem is null, valid);

            if (!string.IsNullOrEmpty(problem))
            {
                Assert.Equal($"kleenestar.core:field.configure.wql.source.{problem}", error);
            }
        }

        /// <summary>
        /// A number or several objects are nothing a filter can depend on.
        /// </summary>
        [Fact]
        public void TryValidate_RefusesSourcesOfAnotherKind()
        {
            Seed(nameof(TryValidate_RefusesSourcesOfAnotherKind));

            Assert.False(ReferenceFilter.TryValidate(ModelClassId, null, "Summary = {Price}", out var error, out var argument));
            Assert.Equal("kleenestar.core:field.configure.wql.source.type", error);
            Assert.Equal("Price", argument);
        }

        /// <summary>
        /// A rule reads the fields of the object a reference names, and still copies the reference
        /// as it is stored.
        /// </summary>
        [Fact]
        public void Expression_ReadsThroughTheReference()
        {
            var catalog = Seed(nameof(Expression_ReadsThroughTheReference));
            var request = Create(RequestId, "phone", ("Device Type", catalog.Phone.Key), ("Device Model", catalog.Apple.Key));
            var evaluation = new FlowEvaluation(name => name == "object" ? (true, request) : (false, null));
            object read(string expression) => FlowExpression.Parse(expression).Evaluate(evaluation);

            Assert.Equal("899", read("object[\"Device Model\"].Price"));
            Assert.Equal(true, read("object[\"Device Model\"].Price <= 1000"));
            Assert.Equal("Smartphone", read("object[\"Device Model\"][\"Device Type\"].summary"));
            Assert.Equal(catalog.Apple.Id.ToString(), read("object[\"Device Model\"]"));
            Assert.Equal(36m, read("object[\"Device Model\"].length"));
            Assert.Null(read("object.Note"));
        }

        /// <summary>
        /// A reference names the fields it follows, and only when there are some.
        /// </summary>
        [Fact]
        public void Sources_AreTheFieldsInBraces()
        {
            Seed(nameof(Sources_AreTheFieldsInBraces));

            Assert.Empty(ReferenceFilter.Sources(FieldOf(RequestId, "Device Type")));

            Assert.Equal(FieldOf(RequestId, "Device Type").Id, Assert.Single(ReferenceFilter.Sources(FieldOf(RequestId, "Device Model"))).Id);
        }

        /// <summary>
        /// A reference edited in place names what it holds, whether the filter still offers it or
        /// not, and carries the stored values its choices depend on.
        /// </summary>
        [Fact]
        public void InlineInput_NamesWhatIsStored()
        {
            var catalog = Seed(nameof(InlineInput_NamesWhatIsStored));
            var type = FieldOf(RequestId, "Device Type");
            var html = Render(catalog.Retired.Id.ToString(), x => x.Id == type.Id ? catalog.Phone.Id.ToString() : null);
            var item = Assert.Single(html.Elements.OfType<HtmlElement>(), x => x.Class == "wx-selection-item");

            Assert.Equal(catalog.Retired.Id.ToString(), item.Id);
            Assert.Equal($"{catalog.Retired.Key} · Nokia", item.GetUserAttribute("data-label"));
            Assert.Equal($"{{\"{ReferenceFilter.SourceParameter(type)}\":\"{catalog.Phone.Id}\"}}", html.GetUserAttribute("data-source-values"));
        }

        /// <summary>
        /// Within one form the fields of the form count, and an object that does not exist has no
        /// name.
        /// </summary>
        [Fact]
        public void InlineInput_InAForm_CarriesNoStoredSources()
        {
            Seed(nameof(InlineInput_InAForm_CarriesNoStoredSources));

            var html = Render(Guid.NewGuid().ToString(), null);

            Assert.DoesNotContain(html.Elements.OfType<HtmlElement>(), x => x.Class == "wx-selection-item");
            Assert.NotEmpty(html.GetUserAttribute("data-sources"));
            Assert.True(string.IsNullOrEmpty(html.GetUserAttribute("data-source-values")));
        }

        /// <summary>
        /// Renders the input of the dependent reference.
        /// </summary>
        /// <param name="data">The stored value.</param>
        /// <param name="stored">Reads the stored values of the other fields, or null.</param>
        /// <returns>The element.</returns>
        private static HtmlElement Render(string data, Func<Field, string> stored)
        {
            var input = Assert.IsAssignableFrom<ControlDataFormItemInputSelection>(ObjectFieldSheet.CreateInlineInput(FieldOf(RequestId, "Device Model"), data, WorkspaceId, stored));

            // a fixture has no sitemap the address could come from
            input.ServiceFactory = _ => DataServiceDescriptor.QueryData("/references");

            return Assert.IsAssignableFrom<HtmlElement>(input.Render(new RenderControlFormContext(null, null, null, null), null));
        }
    }
}
