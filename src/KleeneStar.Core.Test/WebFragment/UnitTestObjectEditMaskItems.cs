using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebFragment.Object;
using KleeneStar.Model.Entities;
using System.Reflection;
using WebExpress.WebApp.WebControl;
using WebExpress.WebUI.WebControl;

namespace KleeneStar.Core.Test.WebFragment
{
    /// <summary>
    /// Tests what the structured edit mask is made of: the fields of the class's edit form,
    /// or the description where the class has none - and nothing about the classification,
    /// which is set in its own dialog and has no place among the answers of a record.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestObjectEditMaskItems
    {
        private static readonly Guid WorkspaceId = Guid.Parse("C3C3C3C3-0000-4000-8000-000000000001");
        private static readonly Guid ClassId = Guid.Parse("C3C3C3C3-0000-4000-8000-000000000002");
        private static readonly Guid LevelId = Guid.Parse("C3C3C3C3-0000-4000-8000-000000000003");
        private static readonly Guid ObjectId = Guid.Parse("C3C3C3C3-0000-4000-8000-000000000004");

        /// <summary>
        /// Seeds a class that classifies its objects with a level nobody is cleared for, and
        /// an unclassified object of it - the constellation the mask used to open with a
        /// warning, although an edit never touches the level.
        /// </summary>
        /// <param name="database">The name of the isolated in-memory database.</param>
        /// <returns>The object.</returns>
        private static Model.Entities.Object Seed(string database)
        {
            CoreHubFixture.Initialize(database);

            using var db = CoreHubFixture.CreateDbContext(database);

            db.Workspaces.Add(new Workspace { Id = WorkspaceId, Key = "ws-mask", Name = "Mask" });
            db.Classes.Add(new Model.Entities.Class { Id = ClassId, Name = "Ticket", WorkspaceId = WorkspaceId });
            db.SecurityLevels.Add(new SecurityLevel
            {
                Id = LevelId,
                Name = "Closed",
                ClassId = ClassId,
                State = SecurityLevelState.Active,
                PermittedGroupIds = []
            });
            db.Objects.Add(new Model.Entities.Object
            {
                Id = ObjectId,
                Key = "MASK-1",
                Summary = "A ticket",
                ClassId = ClassId,
                WorkspaceId = WorkspaceId
            });
            db.SaveChanges();

            return db.Objects.Single(x => x.Id == ObjectId);
        }

        /// <summary>
        /// Builds the items the way the mask does for the given object.
        /// </summary>
        /// <param name="fragment">The mask.</param>
        /// <param name="object">The object, or null.</param>
        /// <returns>The items.</returns>
        private static List<IControlFormItem> Build(ObjectStructuredEditFormFragmentBase fragment, Model.Entities.Object @object)
        {
            var method = typeof(ObjectStructuredEditFormFragmentBase).GetMethod("BuildItems", BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.NotNull(method);

            return Assert.IsAssignableFrom<IEnumerable<IControlFormItem>>(method!.Invoke(fragment, [@object])).ToList();
        }

        /// <summary>
        /// Builds the edit wizard from the supplied object.
        /// </summary>
        /// <param name="fragment">The edit dialog fragment.</param>
        /// <param name="object">The object to edit.</param>
        /// <returns>The populated wizard.</returns>
        private static ControlDataWizard BuildWizard(ObjectEditFormFragment fragment, Model.Entities.Object @object)
        {
            var method = typeof(ObjectEditFormFragment).GetMethod("BuildWizard", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(method);
            return Assert.IsType<ControlDataWizard>(method.Invoke(fragment, [@object]));
        }

        /// <summary>
        /// A class without an edit form leaves the mask with the description alone - no notice
        /// about the classification ahead of it, whoever is asking.
        /// </summary>
        [Fact]
        public void Mask_CarriesNoSecurityLevelNotice()
        {
            var @object = Seed(nameof(Mask_CarriesNoSecurityLevelNotice));
            var fragment = new ObjectEditFormFragment(null!);

            // the anonymous caller is the one cleared for none of the levels, which is what
            // used to put the warning on the mask
            using (CoreHub.SessionManager.BeginIdentity(Guid.Empty))
            {
                var items = Build(fragment, @object);

                Assert.Single(items);
                Assert.Same(fragment.Description, items.Single());
            }
        }

        /// <summary>
        /// The summary titles the mask and is not among its items; it carries the mark the
        /// dialog draws a title input by.
        /// </summary>
        [Fact]
        public void Mask_TitlesItselfByTheSummary()
        {
            var @object = Seed(nameof(Mask_TitlesItselfByTheSummary));
            var fragment = new ObjectEditFormFragment(null!);

            Assert.DoesNotContain(fragment.Summary, Build(fragment, @object));
            Assert.Contains("wx-modal-title-input", fragment.Summary.Classes);
            Assert.Null(fragment.Summary.Label);
        }

        /// <summary>
        /// An object that cannot be resolved yields the description as well rather than
        /// failing the render.
        /// </summary>
        [Fact]
        public void Mask_WithoutObject_FallsBackToTheDescription()
        {
            Seed(nameof(Mask_WithoutObject_FallsBackToTheDescription));
            var fragment = new ObjectEditFormFragment(null!);

            var items = Build(fragment, null);

            Assert.Single(items);
            Assert.Same(fragment.Description, items.Single());
        }

        /// <summary>
        /// Verifies that the wizard presents the title and description before the configured tabs.
        /// </summary>
        /// <param name="kind">The kind of object being edited.</param>
        [Theory]
        [InlineData(ObjectKind.Asset)]
        [InlineData(ObjectKind.Issue)]
        public void Wizard_UsesConfiguredTabsInOrder(string kind)
        {
            // arrange
            var database = $"{nameof(Wizard_UsesConfiguredTabsInOrder)}_{kind}";
            var @object = Seed(database);
            @object.Kind = kind;
            var form = new Form { ClassId = ClassId, FormType = FormType.Edit, State = FormState.Active, Name = "Edit" };
            var summary = new Field { ClassId = ClassId, Name = "Summary", State = FieldState.Active };
            var description = new Field { ClassId = ClassId, Name = "Description", State = FieldState.Active };
            var location = new Field { ClassId = ClassId, Name = "Location", State = FieldState.Active };
            var model = new Field { ClassId = ClassId, Name = "Model", State = FieldState.Active };
            var descriptionTab = new FormTab { Name = "Description", Position = 1 };
            descriptionTab.Elements.Add(new FormGroupElement
            {
                Children =
                [
                    new FormFieldRefElement
                    {
                        FormTabId = descriptionTab.Id,
                        FieldId = description.Id,
                        LabelOverride = "Background",
                        RequiredOverride = true
                    }
                ]
            });
            form.Tabs =
            [
                new FormTab { Name = "Details", Position = 2, Elements = [new FormFieldRefElement { FieldId = model.Id }] },
                descriptionTab,
                new FormTab
                {
                    Name = "Inventory", Position = 0,
                    Elements = [new FormFieldRefElement { FieldId = summary.Id }, new FormFieldRefElement { FieldId = location.Id, Position = 1 }]
                }
            ];
            using (var db = CoreHubFixture.CreateDbContext(database))
            {
                db.Fields.AddRange(summary, description, location, model);
                db.Forms.Add(form);
                db.SaveChanges();
            }
            var fragment = new ObjectEditFormFragment(null!);

            // act
            var wizard = BuildWizard(fragment, @object);
            var pages = wizard.Pages.ToArray();

            // validation
            Assert.Equal(TypeRestFormMode.Edit, wizard.Mode(null));
            Assert.Equal(@object.Id.ToString(), wizard.ItemId(null));
            Assert.NotNull(wizard.ServiceFactory);
            Assert.Equal(["kleenestar.core:object.add.step.object.title", "Inventory", "Details"], pages.Select(p => p.Title(null)));
            var basics = pages[0].Items.Cast<ControlFormItemInputText>().ToArray();
            Assert.Equal(["Summary", "Description"], basics.Select(input => input.Name(null)));
            Assert.Equal("Background", basics[1].Label(null));
            Assert.True(basics[1].Required(null));
            Assert.Equal(TypeEditTextFormat.Wysiwyg, basics[1].Format(null));
            Assert.Equal(["Location", "Model"], pages.Skip(1).Select(p => Assert.IsType<ControlFormItemInputText>(Assert.Single(p.Items)).Name(null)));
        }

        /// <summary>
        /// Verifies that a class without a configured edit form can still edit the title and description.
        /// </summary>
        [Fact]
        public void Wizard_WithoutEditForm_OffersDescription()
        {
            // arrange
            var @object = Seed(nameof(Wizard_WithoutEditForm_OffersDescription));
            var fragment = new ObjectEditFormFragment(null!);

            // act
            var wizard = BuildWizard(fragment, @object);

            // validation
            var page = Assert.Single(wizard.Pages);
            Assert.Equal(["Summary", "Description"], page.Items.Cast<ControlFormItemInputText>().Select(input => input.Name(null)));
        }
    }
}
