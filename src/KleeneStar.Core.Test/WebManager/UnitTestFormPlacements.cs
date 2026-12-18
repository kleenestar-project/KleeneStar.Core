using KleeneStar.Core.Test;
using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebManager;
using KleeneStar.Model.Entities;

namespace KleeneStar.Core.Test.WebManager
{
    /// <summary>
    /// Tests <see cref="FormInheritance.CountPlacements"/>, which feeds the forms column and the
    /// placement quickfilters of the field table: a field counts once per form of the class
    /// overview that places it, contributions of base classes included.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestFormPlacements
    {
        private static readonly Guid WorkspaceId = Guid.Parse("F0A10000-0000-0000-0000-000000000001");
        private static readonly Guid BaseClassId = Guid.Parse("F0A10000-0000-0000-0000-000000000002");
        private static readonly Guid ClassId = Guid.Parse("F0A10000-0000-0000-0000-000000000003");
        private static readonly Guid BaseFieldId = Guid.Parse("F0A10000-0000-0000-0000-000000000004");
        private static readonly Guid PlacedFieldId = Guid.Parse("F0A10000-0000-0000-0000-000000000005");
        private static readonly Guid UnplacedFieldId = Guid.Parse("F0A10000-0000-0000-0000-000000000006");

        /// <summary>
        /// Seeds a base class whose create form places one field, and a derived class whose
        /// create form places a second field and whose edit form places it twice, once in a group.
        /// </summary>
        /// <param name="connectionString">The per-test in-memory database name.</param>
        private static void Seed(string connectionString)
        {
            CoreHubFixture.Initialize(connectionString);

            using var db = CoreHubFixture.CreateDbContext(connectionString);

            if (db.Classes.Any(x => x.Id == ClassId))
            {
                return;
            }

            db.Workspaces.Add(new Workspace { Id = WorkspaceId, Key = "ws-fp", Name = "workspace" });
            db.Classes.Add(new Class { Id = BaseClassId, Name = "Base", AccessModifier = AccessModifier.Public, WorkspaceId = WorkspaceId });
            db.Classes.Add(new Class { Id = ClassId, Name = "Ticket", WorkspaceId = WorkspaceId, InheritedId = BaseClassId });
            db.Fields.Add(new Field { Id = BaseFieldId, Name = "Origin", AccessModifier = AccessModifier.Public, FieldType = FieldType.Text, ClassId = BaseClassId, State = FieldState.Active });
            db.Fields.Add(new Field { Id = PlacedFieldId, Name = "Title", FieldType = FieldType.Text, ClassId = ClassId, State = FieldState.Active });
            db.Fields.Add(new Field { Id = UnplacedFieldId, Name = "Notes", FieldType = FieldType.Text, ClassId = ClassId, State = FieldState.Active });

            db.Forms.Add(Form(BaseClassId, FormType.Create, new FormFieldRefElement { Id = Guid.NewGuid(), FieldId = BaseFieldId }));
            db.Forms.Add(Form(ClassId, FormType.Create, new FormFieldRefElement { Id = Guid.NewGuid(), FieldId = PlacedFieldId }));
            db.Forms.Add(Form(ClassId, FormType.Edit,
                new FormFieldRefElement { Id = Guid.NewGuid(), FieldId = PlacedFieldId, Position = 0 },
                new FormGroupElement
                {
                    Id = Guid.NewGuid(),
                    Label = "More",
                    Position = 1,
                    Children = [new FormFieldRefElement { Id = Guid.NewGuid(), FieldId = PlacedFieldId }]
                }));

            db.SaveChanges();
        }

        /// <summary>
        /// Builds an active form of the given type with one tab holding the elements.
        /// </summary>
        private static Form Form(Guid classId, FormType type, params FormElement[] elements)
        {
            var form = new Form
            {
                Id = Guid.NewGuid(),
                Name = type.ToString(),
                FormType = type,
                State = FormState.Active,
                ClassId = classId
            };
            var tab = new FormTab { Id = Guid.NewGuid(), FormId = form.Id, Name = "Details" };
            foreach (var element in elements)
            {
                element.FormTabId = tab.Id;
                foreach (var child in element.Children)
                {
                    child.FormTabId = tab.Id;
                }
                tab.Elements.Add(element);
            }
            form.Tabs.Add(tab);

            return form;
        }

        /// <summary>
        /// Verifies that a private base field has no placement or override in a derived form.
        /// </summary>
        [Fact]
        public void PrivateFieldStaysInTheDefiningClass()
        {
            // arrange
            const string database = nameof(PrivateFieldStaysInTheDefiningClass);
            Seed(database);
            using var db = CoreHubFixture.CreateDbContext(database);
            db.Fields.Single(x => x.Id == BaseFieldId).AccessModifier = AccessModifier.Private;
            db.SaveChanges();
            var inputs = new List<WebExpress.WebUI.WebControl.IControlFormItemInput>();

            // act
            var form = ObjectFormLayout.ResolveStandardForm(ClassId, FormType.Create);
            _ = ObjectFormLayout.BuildItems(form, ClassId, inputs).ToList();
            var counts = FormInheritance.CountPlacements(ClassId);

            // validation
            Assert.Single(inputs);
            Assert.True(counts.ContainsKey(PlacedFieldId));
            Assert.False(counts.ContainsKey(BaseFieldId));
            Assert.Contains(ClassFields.All(BaseClassId), x => x.Id == BaseFieldId);
            Assert.DoesNotContain(ClassFields.All(ClassId), x => x.Id == BaseFieldId);
            Assert.Throws<InvalidOperationException>(() => CoreHub.FieldManager.SaveOverride(
                new FieldOverride { ClassId = ClassId, FieldId = BaseFieldId, Required = true }));
        }

        /// <summary>
        /// Every form counts a field once; a base class's create form counts through the derived
        /// create form, and a field no form places is missing.
        /// </summary>
        [Fact]
        public void CountPlacements_CountsEachFormOnceWithBaseContributions()
        {
            var connectionString = Guid.NewGuid().ToString();
            Seed(connectionString);

            var counts = FormInheritance.CountPlacements(ClassId);

            Assert.Equal(2, counts[PlacedFieldId]);
            Assert.Equal(1, counts[BaseFieldId]);
            Assert.False(counts.ContainsKey(UnplacedFieldId));
        }
    }
}
