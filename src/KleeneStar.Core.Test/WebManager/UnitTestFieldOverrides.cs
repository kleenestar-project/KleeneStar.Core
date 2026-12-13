using KleeneStar.Core.WebManager;
using KleeneStar.Model.Entities;

namespace KleeneStar.Core.Test.WebManager
{
    /// <summary>
    /// Verifies field inheritance, local reset and stable canonical value binding.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestFieldOverrides
    {
        /// <summary>
        /// Resolves each property independently while preserving cached definitions and field names.
        /// </summary>
        [Fact]
        public void NearestExplicitPropertyWinsWithoutChangingTheDefinition()
        {
            // arrange
            var root = Guid.NewGuid();
            var middle = Guid.NewGuid();
            var leaf = Guid.NewGuid();
            var field = new Field { ClassId = root, Name = "Serial", HelpText = "Base help" };
            FieldOverride[] settings = [
                new() { ClassId = middle, FieldId = field.Id, Label = "Device serial", Required = true, HelpText = "Middle help" },
                new() { ClassId = leaf, FieldId = field.Id, Required = false, HelpText = "" }
            ];

            // act
            var effective = ClassFields.Apply(field, [leaf, middle, root], settings);

            // validation
            Assert.Equal(field.Id, effective.Id);
            Assert.Equal("Serial", effective.Name);
            Assert.Equal("Device serial", effective.DisplayName);
            Assert.False(effective.Required);
            Assert.Equal("", effective.HelpText);
            Assert.Null(field.DisplayName);
            Assert.Equal("Base help", field.HelpText);
        }

        /// <summary>
        /// Restores inherited settings after all local override switches are disabled.
        /// </summary>
        [Fact]
        public void ResetRemovesLocalValuesAndUnrelatedFieldsAreRefused()
        {
            // arrange
            var database = nameof(ResetRemovesLocalValuesAndUnrelatedFieldsAreRefused);
            CoreHubFixture.Initialize(database);
            var workspace = new Workspace { Name = "Fields", Key = "FIELDS" };
            var parent = new Class { Name = "Hardware", AccessModifier = AccessModifier.Public, WorkspaceId = workspace.Id };
            var child = new Class { Name = "Laptop", WorkspaceId = workspace.Id, InheritedId = parent.Id };
            var other = new Class { Name = "Other", WorkspaceId = workspace.Id };
            var field = new Field { Name = "Serial", ClassId = parent.Id, AccessModifier = AccessModifier.Public, HelpText = "Inherited help" };
            using (var db = CoreHubFixture.CreateDbContext(database))
            {
                db.Workspaces.Add(workspace);
                db.Classes.AddRange(parent, child, other);
                db.Fields.Add(field);
                db.SaveChanges();
            }
            CoreHub.FieldManager.SaveOverride(new FieldOverride
            {
                ClassId = child.Id, FieldId = field.Id, Required = true, HelpText = ""
            });
            Assert.True(Assert.Single(ClassFields.All(child.Id)).Required);

            // act
            CoreHub.FieldManager.SaveOverride(new FieldOverride { ClassId = child.Id, FieldId = field.Id });
            var effective = Assert.Single(ClassFields.All(child.Id));

            // validation
            Assert.False(effective.Required);
            Assert.Equal("Inherited help", effective.HelpText);
            Assert.Empty(CoreHub.FieldManager.GetOverrides([child.Id]));
            Assert.Throws<InvalidOperationException>(() => CoreHub.FieldManager.SaveOverride(
                new FieldOverride { ClassId = other.Id, FieldId = field.Id, Required = true }));
            Assert.Throws<InvalidOperationException>(() => CoreHub.FieldManager.SaveOverride(
                new FieldOverride { ClassId = parent.Id, FieldId = field.Id, Required = true }));
        }
    }
}
