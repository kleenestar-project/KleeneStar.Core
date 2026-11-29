using KleeneStar.Core.WebFragment.Field;
using KleeneStar.Core.WebControl;
using KleeneStar.Model.Entities;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebUI.WebControl;

namespace KleeneStar.Core.Test.WebFragment
{
    /// <summary>
    /// Regression tests for the field configuration form's data wiring.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestFieldConfigureFormFragment
    {
        /// <summary>
        /// Verifies that Configure loads and updates the selected field through
        /// the Fields CRUD service.
        /// </summary>
        [Fact]
        public void ConfigureFragment_HasEditDataServiceAndItemId()
        {
            CoreHubFixture.Initialize(nameof(ConfigureFragment_HasEditDataServiceAndItemId));

            var fragment = new FieldConfigureFormFragment(null!);

            Assert.NotNull(fragment.ServiceFactory);
            Assert.NotNull(fragment.ItemId);
            Assert.Equal(RequestMethod.PUT, fragment.Method?.Invoke(null!));
            Assert.Equal("edit", fragment.Mode?.Invoke(null!));
        }

        /// <summary>
        /// Verifies that every remote selection used by Configure declares its
        /// own query service.
        /// </summary>
        [Fact]
        public void ConfigureFragment_RemoteSelectionsHaveDataServices()
        {
            CoreHubFixture.Initialize(nameof(ConfigureFragment_RemoteSelectionsHaveDataServices));

            var fragment = new FieldConfigureFormFragment(null!);

            Assert.NotNull(fragment.WorkflowSelection.ServiceFactory);
            Assert.NotNull(fragment.DefaultPrioritySelection.ServiceFactory);
            Assert.NotNull(fragment.SelectedPriorities.ServiceFactory);
        }

        /// <summary>
        /// Verifies that Cascading uses the hierarchical editor and renders dependent levels.
        /// </summary>
        [Fact]
        public void CascadingOffersPathsInConfiguredOrder()
        {
            // arrange
            var field = new Model.Entities.Field
            {
                Name = "Device",
                FieldType = FieldType.Cascading,
                Options = ["Hardware", "Laptop", "Workstation", "Software"],
                OptionParents = """{"Laptop":"Hardware","Workstation":"Hardware"}"""
            };
            var fragment = new FieldConfigureFormFragment(null!);
            var context = new RenderControlFormContext(null, null, null, null);
            context.SetValue(fragment.Options, new ControlFormInputValueStringList(field.Options));

            // act
            fragment.BuildItems(field.FieldType, optionParents: field.OptionParents);
            var html = fragment.Options.Render(context, null).ToString();
            var input = Assert.IsType<ControlFormItemInputCascading>(ObjectFormLayout.CreateInputForField(field));
            var options = input.Options.ToArray();

            // validation
            Assert.Contains("wx-kleenestar-field-options", html);
            Assert.Contains("data-parent-field=\"OptionParents\"", html);
            Assert.Contains("data-color-css=\"wx-tag-info\"", html);
            Assert.Equal(["Hardware", "Software"], options.Select(option => option.Id));
            Assert.Equal(["Laptop", "Workstation"], options[0].Children.Select(option => option.Id));
            var stored = Assert.IsType<ControlFormInputValueStringList>(
                ObjectFieldSheet.CreateInputValue(input, field, "Software;Laptop"));
            Assert.Equal(["Hardware", "Laptop"], stored.Items);
        }

        /// <summary>
        /// Verifies that Selection stays flat and uses cardinality for its number of choices.
        /// </summary>
        [Fact]
        public void SelectionWithMultipleCardinalityOffersSeveralFlatValues()
        {
            // arrange
            var field = new Model.Entities.Field
            {
                Name = "Device",
                FieldType = FieldType.Selection,
                Cardinality = FieldCardinality.Multiple,
                Options = ["Hardware", "Laptop"],
                OptionParents = """{"Laptop":"Hardware"}"""
            };
            var fragment = new FieldConfigureFormFragment(null!);
            var context = new RenderControlFormContext(null, null, null, null);

            // act
            fragment.BuildItems(field.FieldType, optionParents: field.OptionParents);
            var html = fragment.Options.Render(context, null).ToString();
            var input = Assert.IsType<ControlFormItemInputSelection>(ObjectFormLayout.CreateInputForField(field));

            // validation
            Assert.Contains("wx-kleenestar-field-options", html);
            Assert.DoesNotContain("data-parent-field=", html);
            Assert.True(input.MultiSelect(null));
            Assert.Equal(field.Options, input.Options.Select(option => option.Text(null)));
        }

        /// <summary>
        /// Verifies that Move has a flat options editor and retains the selected values in the object editor.
        /// </summary>
        [Fact]
        public void MoveOffersFlatOptionsAndRetainsStoredValues()
        {
            // arrange
            var field = new Model.Entities.Field
            {
                Name = "Teams",
                FieldType = FieldType.Move,
                Options = ["Support", "Sales"]
            };
            var fragment = new FieldConfigureFormFragment(null!);
            var context = new RenderControlFormContext(null, null, null, null);
            context.SetValue(fragment.Options, new ControlFormInputValueStringList(field.Options));
            const string stored = "Sales, Former team";

            // act
            fragment.BuildItems(field.FieldType);
            var html = fragment.Options.Render(context, null).ToString();
            var input = Assert.IsType<ControlFormItemInputMove>(ObjectFieldSheet.CreateDialogInput(field, stored));
            var value = Assert.IsType<ControlFormInputValueStringList>(ObjectFieldSheet.CreateInputValue(input, field, stored));

            // validation
            Assert.Contains("wx-kleenestar-field-options", html);
            Assert.DoesNotContain("data-parent-field=", html);
            Assert.Equal(["Support", "Sales", "Former team"], input.Options.Select(option => option.Id));
            Assert.Equal(["Sales", "Former team"], value.Items);
        }
    }
}
