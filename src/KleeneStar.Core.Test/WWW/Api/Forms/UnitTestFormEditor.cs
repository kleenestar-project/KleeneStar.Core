using KleeneStar.Core.Test;
using KleeneStar.Model.Entities;
using Microsoft.EntityFrameworkCore;
using System.Reflection;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.Test.WWW.Api.Forms
{
    /// <summary>
    /// Tests the save of the visual form editor
    /// (<see cref="KleeneStar.Core.WWW.Api._1_.Forms.FormEditor"/>): the structure the editor
    /// sends is stored through the model, a field node is resolved by whatever identifies it,
    /// and what cannot be stored faithfully is refused rather than dropped.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestFormEditor
    {
        private static readonly Guid WorkspaceId = Guid.Parse("F0E10000-0000-0000-0000-000000000001");
        private static readonly Guid ClassId = Guid.Parse("F0E10000-0000-0000-0000-000000000002");
        private static readonly Guid FormId = Guid.Parse("F0E10000-0000-0000-0000-000000000003");
        private static readonly Guid TitleFieldId = Guid.Parse("F0E10000-0000-0000-0000-000000000004");
        private static readonly Guid PriorityFieldId = Guid.Parse("F0E10000-0000-0000-0000-000000000005");
        private static readonly Guid AdministratorId = Guid.Parse("F0E10000-0000-0000-0000-000000000006");
        private static readonly Guid OutsiderId = Guid.Parse("F0E10000-0000-0000-0000-000000000007");

        /// <summary>
        /// Seeds a class with two fields and an empty form on it.
        /// </summary>
        /// <param name="connectionString">The per-test in-memory database name.</param>
        private static void Seed(string connectionString)
        {
            CoreHubFixture.Initialize(connectionString);

            using var db = CoreHubFixture.CreateDbContext(connectionString);

            if (db.Forms.Any(x => x.Id == FormId))
            {
                return;
            }

            db.Workspaces.Add(new Workspace { Id = WorkspaceId, Key = "ws-fe", Name = "workspace" });
            db.Classes.Add(new Class { Id = ClassId, Name = "Ticket", WorkspaceId = WorkspaceId });
            db.Forms.Add(new Form { Id = FormId, Name = "Standard", Description = "The standard form", FormType = FormType.Default, ClassId = ClassId });
            db.Fields.AddRange
            (
                new Field { Id = TitleFieldId, Name = "Title", FieldType = FieldType.Text, ClassId = ClassId, State = FieldState.Active },
                new Field { Id = PriorityFieldId, Name = "Priority", FieldType = FieldType.Priority, ClassId = ClassId, State = FieldState.Active }
            );

            // the workspace is unadministered, so its structure is the installation's
            // administrators' to change - the saves below act as one of them
            var administrators = new Group { Id = Group.AdministratorsId, Name = "Admin" };
            db.Groups.Add(administrators);
            db.Identities.Add(new Identity
            {
                Id = AdministratorId,
                Name = "Administrator",
                UserName = "administrator",
                Email = "administrator@example.com",
                PasswordHash = "x",
                GroupMemberships = [new IdentityGroupMembership { Group = administrators }]
            });
            db.Identities.Add(new Identity { Id = OutsiderId, Name = "Outsider", UserName = "outsider", Email = "outsider@example.com", PasswordHash = "x" });

            db.SaveChanges();
        }

        /// <summary>
        /// Invokes the protected save of the endpoint.
        /// </summary>
        /// <param name="item">The structure as the editor would send it.</param>
        /// <returns>The structure the endpoint answers.</returns>
        private static RestApiFormEditorItem Update(RestApiFormEditorItem item)
        {
            using (CoreHub.SessionManager.BeginIdentity(AdministratorId))
            {
                return Invoke<RestApiFormEditorItem>("UpdateItem", [FormId.ToString(), item, null, null]);
            }
        }

        /// <summary>
        /// Invokes the protected load of the endpoint.
        /// </summary>
        /// <returns>The structure the endpoint answers.</returns>
        private static RestApiFormEditorItem Retrieve()
        {
            return Invoke<RestApiFormEditorItem>("RetrieveItem", [FormId.ToString(), null, null]);
        }

        /// <summary>
        /// Invokes a protected member of the sealed endpoint, unwrapping the reflection envelope
        /// so a test can assert on the exception the endpoint throws.
        /// </summary>
        private static T Invoke<T>(string name, object[] args)
        {
            var endpoint = new KleeneStar.Core.WWW.Api._1_.Forms.FormEditor();
            var method = typeof(KleeneStar.Core.WWW.Api._1_.Forms.FormEditor)
                .GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.NotNull(method);

            try
            {
                return (T)method.Invoke(endpoint, args);
            }
            catch (TargetInvocationException ex) when (ex.InnerException is not null)
            {
                throw ex.InnerException;
            }
        }

        /// <summary>
        /// Builds the payload of a field node the way the editor does for a node it created
        /// itself: a generated id, the label of the catalog entry it was picked from.
        /// </summary>
        private static RestApiFormEditorFieldItem PickedField(string label, string id = null)
        {
            return new RestApiFormEditorFieldItem { Id = id ?? "n" + Guid.NewGuid().ToString("N")[..8], Label = label, Type = "string" };
        }

        /// <summary>
        /// The structure the editor sends is stored: tabs in order, a group with its layout, a
        /// field picked from the catalog (identified by its label) and one whose id the client
        /// kept from the catalog (identified by the field id). The answer carries the stored
        /// version and the editor's layout ids.
        /// </summary>
        [Fact]
        public void UpdateItem_StoresTheStructureAndAnswersTheStoredVersion()
        {
            Seed(nameof(UpdateItem_StoresTheStructureAndAnswersTheStoredVersion));

            var saved = Update(new RestApiFormEditorItem
            {
                FormId = FormId.ToString(),
                FormName = "Standard",
                FormDescription = "  edited  ",
                Version = 0,
                Tabs =
                [
                    new RestApiFormEditorTabItem
                    {
                        Id = "t1",
                        Name = "Main",
                        Children =
                        [
                            new RestApiFormEditorGroupItem
                            {
                                Id = "g1",
                                Label = "Head",
                                Layout = "col-vertical",
                                Children = [PickedField("Title")]
                            },
                            PickedField("Priority", PriorityFieldId.ToString())
                        ]
                    },
                    new RestApiFormEditorTabItem { Id = "t2", Name = "Details", Children = [] }
                ]
            });

            Assert.Equal(1, saved.Version);
            Assert.Equal("edited", saved.FormDescription);

            var tabs = saved.Tabs.ToList();
            Assert.Equal(2, tabs.Count);
            Assert.Equal("Main", tabs[0].Name);
            Assert.Equal("Details", tabs[1].Name);

            var children = tabs[0].Children.ToList();
            var group = Assert.IsType<RestApiFormEditorGroupItem>(children[0]);
            Assert.Equal("col-vertical", group.Layout);
            var title = Assert.IsType<RestApiFormEditorFieldItem>(Assert.Single(group.Children));
            Assert.Equal("Title", title.Label);
            var priority = Assert.IsType<RestApiFormEditorFieldItem>(children[1]);
            Assert.Equal("Priority", priority.Label);

            // what the model holds is the reference, not the label
            var stored = CoreHub.FormManager.GetFormWithStructure(FormId);
            Assert.Equal(1, stored.Version);
            var storedGroup = Assert.IsType<FormGroupElement>(stored.Tabs[0].Elements[0]);
            Assert.Equal(FormGroupLayout.ColumnVertical, storedGroup.Layout);
            Assert.Equal(TitleFieldId, Assert.IsType<FormFieldRefElement>(Assert.Single(storedGroup.Children)).FieldId);
            Assert.Equal(PriorityFieldId, Assert.IsType<FormFieldRefElement>(stored.Tabs[0].Elements[1]).FieldId);
        }

        /// <summary>
        /// A node loaded from the stored structure carries the element id, and that id resolves
        /// it even when the editor changed its label - the label is presentation of the field's
        /// name, and the element says which field.
        /// </summary>
        [Fact]
        public void UpdateItem_ResolvesALoadedNodeByItsElement()
        {
            Seed(nameof(UpdateItem_ResolvesALoadedNodeByItsElement));

            Update(new RestApiFormEditorItem
            {
                FormName = "Standard",
                Version = 0,
                Tabs = [new RestApiFormEditorTabItem { Name = "Main", Children = [PickedField("Priority")] }]
            });

            var loaded = Retrieve();
            var node = Assert.IsType<RestApiFormEditorFieldItem>(Assert.Single(Assert.Single(loaded.Tabs).Children));
            Assert.True(Guid.TryParse(node.Id, out _));

            node.Label = "Urgency";

            var saved = Update(loaded);

            Assert.Equal(2, saved.Version);
            var stored = CoreHub.FormManager.GetFormWithStructure(FormId);
            Assert.Equal(PriorityFieldId, Assert.IsType<FormFieldRefElement>(Assert.Single(stored.Tabs[0].Elements)).FieldId);

            // the local label changes while the referenced field remains the same
            Assert.Equal("Urgency", Assert.IsType<RestApiFormEditorFieldItem>(Assert.Single(saved.Tabs.First().Children)).Label);
        }

        /// <summary>
        /// A field node that names nothing the class defines - a node the editor built and then
        /// renamed - is refused with the label, and nothing is written.
        /// </summary>
        [Fact]
        public void UpdateItem_RefusesAFieldTheClassDoesNotDefine()
        {
            Seed(nameof(UpdateItem_RefusesAFieldTheClassDoesNotDefine));

            var ex = Assert.Throws<InvalidOperationException>(() => Update(new RestApiFormEditorItem
            {
                FormName = "Standard",
                Version = 0,
                Tabs = [new RestApiFormEditorTabItem { Name = "Main", Children = [PickedField("Title"), PickedField("Severity")] }]
            }));

            Assert.Contains("Severity", ex.Message);
            Assert.Contains("Ticket", ex.Message);

            var stored = CoreHub.FormManager.GetFormWithStructure(FormId);
            Assert.Equal(0, stored.Version);
            Assert.Empty(stored.Tabs);
        }

        /// <summary>
        /// The version the editor loaded is the one it may overwrite: a second editor that saved
        /// in between makes the first one's save stale, and the stale save is refused instead of
        /// silently undoing the other's work.
        /// </summary>
        [Fact]
        public void UpdateItem_RefusesAStaleVersion()
        {
            Seed(nameof(UpdateItem_RefusesAStaleVersion));

            Update(new RestApiFormEditorItem { FormName = "Standard", Version = 0, Tabs = [] });

            Assert.Throws<DbUpdateConcurrencyException>(() =>
                Update(new RestApiFormEditorItem { FormName = "Standard", Version = 0, Tabs = [] }));

            var saved = Update(new RestApiFormEditorItem { FormName = "Standard", Version = 1, Tabs = [] });
            Assert.Equal(2, saved.Version);
        }

        /// <summary>
        /// A save that carries no tabs clears the structure, a blank name does not rename the
        /// form, a blank tab name is given one, and an unknown layout falls back to vertical.
        /// </summary>
        [Fact]
        public void UpdateItem_NormalizesWhatTheEditorLeavesBlank()
        {
            Seed(nameof(UpdateItem_NormalizesWhatTheEditorLeavesBlank));

            var saved = Update(new RestApiFormEditorItem
            {
                FormName = "   ",
                Version = 0,
                Tabs =
                [
                    new RestApiFormEditorTabItem
                    {
                        Name = " ",
                        Children = [new RestApiFormEditorGroupItem { Label = "Box", Layout = "diagonal", Children = null }]
                    }
                ]
            });

            Assert.Equal("Standard", saved.FormName);
            var tab = Assert.Single(saved.Tabs);
            Assert.Equal("Tab 1", tab.Name);
            var group = Assert.IsType<RestApiFormEditorGroupItem>(Assert.Single(tab.Children));
            Assert.Equal("vertical", group.Layout);
            Assert.Empty(group.Children);

            var cleared = Update(new RestApiFormEditorItem { FormName = "Standard", Version = 1, Tabs = null });

            Assert.Equal(2, cleared.Version);
            Assert.Empty(cleared.Tabs);
            Assert.Empty(CoreHub.FormManager.GetFormWithStructure(FormId).Tabs);
        }

        /// <summary>
        /// The load answers the stored version, not a constant, so the first save of a fresh
        /// form carries the version the store expects.
        /// </summary>
        [Fact]
        public void RetrieveItem_AnswersTheStoredVersion()
        {
            Seed(nameof(RetrieveItem_AnswersTheStoredVersion));

            Assert.Equal(0, Retrieve().Version);

            Update(new RestApiFormEditorItem { FormName = "Standard", Version = 0, Tabs = [] });

            Assert.Equal(1, Retrieve().Version);
            Assert.Equal("Ticket", Retrieve().ClassName);
        }

        /// <summary>
        /// A description written through the form's dialog is a prose document: the editor,
        /// which prints the description as text in its preview, is shown its words, and a save
        /// that sends the words back unchanged keeps the document.
        /// </summary>
        [Fact]
        public void RetrieveItem_ShowsTheWordsOfADescriptionDocument()
        {
            Seed(nameof(RetrieveItem_ShowsTheWordsOfADescriptionDocument));

            const string document = "{\"version\":1,\"doc\":{\"type\":\"doc\",\"children\":[{\"type\":\"p\",\"children\":[{\"type\":\"text\",\"text\":\"Checked before go-live.\"}]}]}}";
            using (var db = CoreHubFixture.CreateDbContext(nameof(RetrieveItem_ShowsTheWordsOfADescriptionDocument)))
            {
                db.Forms.Single(x => x.Id == FormId).Description = document;
                db.SaveChanges();
            }

            var loaded = Retrieve();
            Assert.Equal("Checked before go-live.", loaded.FormDescription);

            Update(new RestApiFormEditorItem { FormName = "Standard", FormDescription = loaded.FormDescription, Version = 0, Tabs = [] });

            Assert.Equal(document, CoreHub.FormManager.GetForm(FormId).Description);
            Assert.Equal("Checked before go-live.", Retrieve().FormDescription);
        }

        /// <summary>
        /// A save that names an unknown form is refused, not answered with an empty structure.
        /// </summary>
        [Fact]
        public void UpdateItem_RefusesAnUnknownForm()
        {
            Seed(nameof(UpdateItem_RefusesAnUnknownForm));

            Assert.Throws<InvalidOperationException>(() =>
                Invoke<RestApiFormEditorItem>("UpdateItem", [Guid.NewGuid().ToString(), new RestApiFormEditorItem { Tabs = [] }, null, null]));

            Assert.Throws<ArgumentException>(() =>
                Invoke<RestApiFormEditorItem>("UpdateItem", ["not-a-guid", new RestApiFormEditorItem { Tabs = [] }, null, null]));
        }

        /// <summary>
        /// A form is part of its class's structure, so a caller who may not administer the class
        /// - here an account outside the administrators on an unadministered workspace, and a
        /// caller who is not signed in - cannot save it; the stored version does not move.
        /// </summary>
        [Fact]
        public void UpdateItem_RefusesACallerWhoMayNotAdministerTheClass()
        {
            Seed(nameof(UpdateItem_RefusesACallerWhoMayNotAdministerTheClass));

            foreach (var caller in new[] { OutsiderId, Guid.Empty })
            {
                using (CoreHub.SessionManager.BeginIdentity(caller))
                {
                    Assert.Throws<UnauthorizedAccessException>(() =>
                        Invoke<RestApiFormEditorItem>("UpdateItem", [FormId.ToString(), new RestApiFormEditorItem { FormName = "Standard", Version = 0, Tabs = [] }, null, null]));
                }
            }

            Assert.Equal(0, Retrieve().Version);
        }
        /// <summary>
        /// Seeds inherited standard layouts with distinct fields and matching form slots.
        /// </summary>
        /// <param name="database">The isolated database name.</param>
        /// <param name="localTab">The name of the derived form's tab.</param>
        /// <returns>The base standard form identifier.</returns>
        private static Guid SeedInheritance(string database, string localTab = "PC")
        {
            Seed(database);
            var hardwareId = Guid.NewGuid();
            var baseFormId = Guid.NewGuid();
            var baseFieldId = Guid.NewGuid();
            using (var db = CoreHubFixture.CreateDbContext(database))
            {
                db.Classes.Add(new Class { Id = hardwareId, WorkspaceId = WorkspaceId, Name = "Hardware", IsAbstract = true, AccessModifier = AccessModifier.Public });
                db.Classes.Single(x => x.Id == ClassId).InheritedId = hardwareId;
                db.Forms.Add(new Form { Id = baseFormId, ClassId = hardwareId, Name = "Standard", State = FormState.Active });
                db.Forms.Single(x => x.Id == FormId).State = FormState.Active;
                db.Fields.Add(new Field { Id = baseFieldId, ClassId = hardwareId, AccessModifier = AccessModifier.Public, Name = "Serial", FieldType = FieldType.Text, State = FieldState.Active });
                foreach (var type in new[] { FormType.Create, FormType.Edit, FormType.View })
                {
                    db.Forms.Add(new Form { ClassId = hardwareId, Name = type.ToString(), FormType = type, State = FormState.Active });
                    db.Forms.Add(new Form { ClassId = ClassId, Name = type.ToString(), FormType = type, State = FormState.Active });
                }
                db.Forms.Add(new Form { ClassId = hardwareId, Name = "Custom", State = FormState.Active });
                db.SaveChanges();
            }
            CoreHub.FormManager.SaveFormStructure(baseFormId, new Model.Forms.FormStructureSnapshot
            {
                FormName = "Standard",
                Tabs = [new Model.Forms.TabSnapshot { Name = "Hardware", Children = [new Model.Forms.GroupSnapshot
                {
                    Label = "Identification", Children = [new Model.Forms.FieldRefSnapshot { FieldId = baseFieldId }]
                }] }]
            }, 0);
            CoreHub.FormManager.SaveFormStructure(FormId, new Model.Forms.FormStructureSnapshot
            {
                FormName = "Standard",
                Tabs = [new Model.Forms.TabSnapshot { Name = localTab, Children = [new Model.Forms.FieldRefSnapshot { FieldId = TitleFieldId }] }]
            }, 0);
            return baseFormId;
        }

        /// <summary>
        /// Verifies that a publication keeps the placement of an inherited field that is hidden
        /// at the moment, so it returns once the field is visible again.
        /// </summary>
        [Fact]
        public void PublishKeepsPlacementsOfHiddenFields()
        {
            // arrange
            const string database = nameof(PublishKeepsPlacementsOfHiddenFields);
            SeedInheritance(database);
            Guid serialId;
            using (var db = CoreHubFixture.CreateDbContext(database))
            {
                serialId = db.Fields.Single(x => x.Name == "Serial").Id;
            }
            CoreHub.FormManager.SaveFormStructure(FormId, new Model.Forms.FormStructureSnapshot
            {
                FormName = "Standard",
                Tabs = [new Model.Forms.TabSnapshot { Name = "PC", Children =
                [
                    new Model.Forms.FieldRefSnapshot { FieldId = TitleFieldId },
                    new Model.Forms.FieldRefSnapshot { FieldId = serialId }
                ] }]
            }, 1);
            void SetModifier(AccessModifier modifier)
            {
                using var db = CoreHubFixture.CreateDbContext(database);
                db.Fields.Single(x => x.Id == serialId).AccessModifier = modifier;
                db.SaveChanges();
            }
            SetModifier(AccessModifier.Private);

            // act
            var hidden = Retrieve();
            Update(hidden);
            var stored = CoreHub.FormManager.GetFormWithStructure(FormId);
            SetModifier(AccessModifier.Public);
            var visible = Retrieve();

            // validation
            Assert.DoesNotContain(hidden.Tabs.SelectMany(x => x.Children).OfType<RestApiFormEditorFieldItem>(), x => x.Label == "Serial");
            Assert.Equal(new[] { TitleFieldId, serialId },
                Assert.Single(stored.Tabs).Elements.OrderBy(x => x.Position).OfType<FormFieldRefElement>().Select(x => x.FieldId));
            Assert.Contains(visible.Tabs.Single(x => x.Name == "PC").Children.OfType<RestApiFormEditorFieldItem>(), x => x.Label == "Serial");
        }

        /// <summary>
        /// Verifies that standard slots occur once while custom inherited forms remain available.
        /// </summary>
        [Fact]
        public void InheritanceCombinesStandardSlotsAndStructures()
        {
            // arrange
            SeedInheritance(nameof(InheritanceCombinesStandardSlotsAndStructures));

            // act
            var forms = global::KleeneStar.Core.WebManager.FormInheritance.GetForms(ClassId);
            var item = Retrieve();
            var runtime = global::KleeneStar.Core.WebControl.ObjectFormLayout.ResolveStandardForm(ClassId, FormType.Default);

            // validation
            Assert.Equal(5, forms.Count);
            Assert.Single(forms, x => x.Name == "Standard");
            Assert.All(new[] { FormType.Create, FormType.Edit, FormType.View }, type => Assert.Single(forms, x => x.FormType == type));
            Assert.Equal(new[] { "Hardware", "PC" }, item.Tabs.Select(x => x.Name));
            Assert.Equal(2, runtime.Tabs.Count);
            var inheritedGroup = Assert.IsType<RestApiFormEditorGroupItem>(item.Tabs.First().Children.Single());
            Assert.Equal("Serial", Assert.IsType<RestApiFormEditorFieldItem>(inheritedGroup.Children.Single()).Label);
        }

        /// <summary>
        /// Verifies that saving a combined form persists only its local tabs and remains stable on reload.
        /// </summary>
        [Fact]
        public void InheritedEditorRoundTripPreservesBaseDefinitions()
        {
            // arrange
            var baseFormId = SeedInheritance(nameof(InheritedEditorRoundTripPreservesBaseDefinitions));
            var item = Retrieve();
            item.Tabs.Last().Name = "Local details";

            // act
            var saved = Update(item);
            var reloaded = Retrieve();

            // validation
            Assert.Equal(2, saved.Tabs.Count());
            Assert.Equal(2, reloaded.Tabs.Count());
            Assert.Equal("Local details", Assert.Single(CoreHub.FormManager.GetFormWithStructure(FormId).Tabs).Name);
            var baseForm = CoreHub.FormManager.GetFormWithStructure(baseFormId);
            Assert.Equal("Hardware", Assert.Single(baseForm.Tabs).Name);
            Assert.Equal(1, baseForm.Version);
        }

        /// <summary>
        /// Verifies that inherited presentation is managed by fields and ignored by layout updates.
        /// </summary>
        [Fact]
        public void InheritedPresentationIsManagedThroughFields()
        {
            // arrange
            var baseFormId = SeedInheritance(nameof(InheritedPresentationIsManagedThroughFields));
            var item = Retrieve();
            var group = Assert.IsType<RestApiFormEditorGroupItem>(item.Tabs.First().Children.Single());
            var field = Assert.IsType<RestApiFormEditorFieldItem>(group.Children.Single());
            var fieldId = Guid.Parse(field.Id);
            field.Label = "Ignored editor label";
            field.Required = true;
            field.Help = "Ignored editor help";

            // act
            Update(item);
            CoreHub.FieldManager.SaveOverride(new FieldOverride
            {
                ClassId = ClassId, FieldId = fieldId, Label = "PC serial",
                Required = true, HelpText = "Find the number on the chassis."
            });
            var effective = global::KleeneStar.Core.WebManager.FormInheritance.GetStructure(FormId);
            var inputs = new List<WebExpress.WebUI.WebControl.IControlFormItemInput>();
            global::KleeneStar.Core.WebControl.ObjectFormLayout.BuildItems(effective, ClassId, inputs).ToList();

            // validation
            var input = Assert.Single(inputs, candidate => candidate.Label(null) == "PC serial");
            Assert.Equal("Serial", input.Name(null));
            Assert.True(input.Required(null));
            Assert.Equal("Find the number on the chassis.", input.Help(null));
            Assert.All(global::KleeneStar.Core.WebControl.ObjectFieldSheet.Flatten(effective.Tabs.SelectMany(tab => tab.Elements)),
                node => Assert.Null(node.LabelOverride));
            Assert.Equal("Serial", CoreHub.FieldManager.GetField(fieldId).Name);
            Assert.False(CoreHub.FieldManager.GetField(fieldId).Required);
            Assert.Equal(1, CoreHub.FormManager.GetFormWithStructure(baseFormId).Version);
        }

        /// <summary>
        /// Verifies that an inherited field cannot be inserted again in another tab or group.
        /// </summary>
        [Fact]
        public void DuplicateInheritedFieldAcrossTabsIsRefused()
        {
            // arrange
            SeedInheritance(nameof(DuplicateInheritedFieldAcrossTabsIsRefused));
            var item = Retrieve();
            var inherited = Assert.IsType<RestApiFormEditorFieldItem>(
                Assert.IsType<RestApiFormEditorGroupItem>(item.Tabs.First().Children.Single()).Children.Single());
            item.Tabs.Last().Children = item.Tabs.Last().Children.Concat([new RestApiFormEditorGroupItem
            {
                Label = "Nested", Layout = "vertical",
                Children = [new RestApiFormEditorFieldItem { Id = inherited.Id, Label = "Local alias", Type = inherited.Type }]
            }]).ToList();

            // act
            var failure = Assert.Throws<InvalidOperationException>(() => Update(item));

            // validation
            Assert.Contains("only occur once", failure.Message);
            Assert.Equal(1, CoreHub.FormManager.GetFormWithStructure(FormId).Version);
        }

        /// <summary>
        /// Verifies that a derived tab named like an inherited one extends it instead of opening
        /// a second tab of the same name.
        /// </summary>
        [Fact]
        public void DerivedTabOfSameNameExtendsInheritedTab()
        {
            // arrange
            SeedInheritance(nameof(DerivedTabOfSameNameExtendsInheritedTab), " hardware ");

            // act
            var effective = global::KleeneStar.Core.WebManager.FormInheritance.GetStructure(FormId, out var inherited);
            var item = Retrieve();

            // validation
            var tab = Assert.Single(effective.Tabs);
            Assert.Equal("Hardware", tab.Name);
            Assert.Equal(FormId, tab.FormId);
            Assert.Equal(1, inherited[tab.Id]);
            var editorTab = Assert.Single(item.Tabs);
            Assert.IsType<RestApiFormEditorGroupItem>(editorTab.Children.First());
            Assert.Equal(TitleFieldId.ToString(), Assert.IsType<RestApiFormEditorFieldItem>(editorTab.Children.Last()).Id);
        }

        /// <summary>
        /// Verifies that a field a derived class defines under the name of an inherited field
        /// overrides it: the class lists it once, and the inherited placement shows the
        /// overriding field once, even where the derived form places it as well.
        /// </summary>
        /// <param name="placeLocally">Whether the derived form places the overriding field too.</param>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void FieldOfSameNameOverridesInheritedField(bool placeLocally)
        {
            // arrange
            var database = nameof(FieldOfSameNameOverridesInheritedField) + placeLocally;
            SeedInheritance(database, "Hardware");
            var overridingId = Guid.NewGuid();
            using (var db = CoreHubFixture.CreateDbContext(database))
            {
                db.Fields.Add(new Field { Id = overridingId, ClassId = ClassId, Name = "serial", FieldType = FieldType.Text, State = FieldState.Active });
                db.SaveChanges();
            }

            if (placeLocally)
            {
                CoreHub.FormManager.SaveFormStructure(FormId, new Model.Forms.FormStructureSnapshot
                {
                    FormName = "Standard",
                    Tabs = [new Model.Forms.TabSnapshot { Name = "Hardware", Children = [
                        new Model.Forms.FieldRefSnapshot { FieldId = TitleFieldId },
                        new Model.Forms.FieldRefSnapshot { FieldId = overridingId }] }]
                }, 1);
            }

            // act
            var fields = global::KleeneStar.Core.WebManager.ClassFields.All(ClassId).ToList();
            var effective = global::KleeneStar.Core.WebManager.FormInheritance.GetStructure(FormId);
            var placed = global::KleeneStar.Core.WebControl.ObjectFieldSheet
                .Flatten(effective.Tabs.SelectMany(tab => tab.Elements)).Select(x => x.FieldId).ToList();

            // validation
            Assert.Equal(overridingId, Assert.Single(fields, x => string.Equals(x.Name, "Serial", StringComparison.OrdinalIgnoreCase)).Id);
            Assert.Single(effective.Tabs);
            Assert.Equal(1, placed.Count(x => x == overridingId));
            Assert.Equal(2, placed.Count);
        }

        /// <summary>
        /// Verifies that saving an extended inherited tab stores only the extension.
        /// </summary>
        [Fact]
        public void ExtendedInheritedTabStoresOnlyTheExtension()
        {
            // arrange
            var baseFormId = SeedInheritance(nameof(ExtendedInheritedTabStoresOnlyTheExtension), "Hardware");
            var item = Retrieve();
            var tab = Assert.Single(item.Tabs);
            tab.Children = tab.Children.Concat([new RestApiFormEditorFieldItem { Id = PriorityFieldId.ToString(), Label = "Priority", Type = "string" }]).ToList();

            // act
            Update(item);
            var reloaded = Retrieve();

            // validation
            var local = Assert.Single(CoreHub.FormManager.GetFormWithStructure(FormId).Tabs);
            Assert.Equal("Hardware", local.Name);
            Assert.Equal(new[] { TitleFieldId, PriorityFieldId },
                local.Elements.OrderBy(x => x.Position).Cast<FormFieldRefElement>().Select(x => x.FieldId));
            Assert.Equal(3, Assert.Single(reloaded.Tabs).Children.Count());
            Assert.Equal(1, CoreHub.FormManager.GetFormWithStructure(baseFormId).Version);
        }

        /// <summary>
        /// Verifies that an inherited tab the derived form adds a field to is extended under its
        /// name, and that removing the addition again leaves no local tab behind.
        /// </summary>
        [Fact]
        public void InheritedTabExtensionRoundTrip()
        {
            // arrange
            SeedInheritance(nameof(InheritedTabExtensionRoundTrip));
            var item = Retrieve();
            item.Tabs.First().Children = item.Tabs.First().Children
                .Concat([new RestApiFormEditorFieldItem { Id = PriorityFieldId.ToString(), Label = "Priority", Type = "string" }]).ToList();

            // act
            Update(item);
            var extended = Retrieve();
            var extendedNames = extended.Tabs.Select(x => x.Name).ToList();
            var extendedCount = extended.Tabs.First().Children.Count();
            extended.Tabs.First().Children = extended.Tabs.First().Children.Take(1).ToList();
            Update(extended);
            var restored = Retrieve();

            // validation
            Assert.Equal(new[] { "Hardware", "PC" }, extendedNames);
            Assert.Equal(2, extendedCount);
            Assert.Equal(new[] { "Hardware", "PC" }, restored.Tabs.Select(x => x.Name));
            Assert.Equal("PC", Assert.Single(CoreHub.FormManager.GetFormWithStructure(FormId).Tabs).Name);
        }

    }
}
