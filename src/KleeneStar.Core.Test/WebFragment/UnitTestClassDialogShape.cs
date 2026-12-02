using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebFragment.Class;
using KleeneStar.Model.Entities;
using System.Collections;
using System.Reflection;
using WebExpress.WebApp.WebApiControl;
using WebExpress.WebApp.WebControl;
using WebExpress.WebUI.WebControl;

namespace KleeneStar.Core.Test.WebFragment
{
    /// <summary>
    /// Verifies the class creation and editing wizards and the clone dialog.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestClassDialogShape
    {
        /// <summary>
        /// Reads the items a form fragment registered.
        /// </summary>
        /// <param name="fragment">The fragment.</param>
        /// <returns>The items.</returns>
        private static List<object> Items(object fragment)
        {
            var property = fragment.GetType().GetProperty("Items", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

            Assert.NotNull(property);

            return (property!.GetValue(fragment) as IEnumerable)!.Cast<object>().ToList();
        }

        /// <summary>
        /// Verifies that editing loads the class into three steps and keeps its name editable.
        /// </summary>
        [Fact]
        public void EditDialog_LoadsClassIntoWizard()
        {
            // arrange
            CoreHubFixture.Initialize(nameof(EditDialog_LoadsClassIntoWizard));

            // act
            var fragment = new ClassEditFormFragment(null!);
            var pages = fragment.Pages.Cast<ControlDataWizardPage>().ToList();

            // validation
            Assert.Equal(TypeRestFormMode.Edit, fragment.Mode(null));
            Assert.Equal(new[] { "step-details", "step-structure", "step-settings" }, pages.Select(x => x.Id));
            Assert.Contains(fragment.ClassName, pages[0].Items);
            Assert.Contains(fragment.BlueprintSelection, pages[1].Items);
            Assert.Contains(fragment.ClassIsAbstract, pages[2].Items);
            Assert.NotNull(fragment.ItemId);
            Assert.NotNull(fragment.ServiceFactory);
            Assert.NotNull(fragment.ClassName.ServiceFactory);
            Assert.True(fragment.ClassName.Required(null));
            Assert.Equal(nameof(Model.Entities.Class.Name), fragment.ClassName.Name(null));
        }

        /// <summary>
        /// Verifies that creating carries the workspace and all settings across the wizard steps.
        /// </summary>
        [Fact]
        public void AddDialog_CarriesTheWorkspace()
        {
            // arrange
            CoreHubFixture.Initialize(nameof(AddDialog_CarriesTheWorkspace));

            // act
            var fragment = new ClassAddFormFragment(null!);
            var pages = fragment.Pages.Cast<ControlDataWizardPage>().ToList();

            // validation
            Assert.Equal(TypeRestFormMode.Add, fragment.Mode(null));
            Assert.Equal(new[] { "step-details", "step-structure", "step-settings" }, pages.Select(x => x.Id));
            Assert.IsType<PresetHiddenInput>(fragment.WorkspaceId);
            Assert.Equal(nameof(Model.Entities.Class.WorkspaceId), fragment.WorkspaceId.Name(null));
            Assert.NotNull(fragment.WorkspaceId.Value);
            Assert.Contains(fragment.WorkspaceId, pages[0].Items);
            Assert.Contains(fragment.ClassName, pages[0].Items);
            Assert.Contains(fragment.InheritedSelection, pages[1].Items);
            Assert.Contains(fragment.ClassIsAbstract, pages[2].Items);
            Assert.NotNull(fragment.ServiceFactory);
        }

        /// <summary>
        /// The clone dialog asks for the name in the body as well, through the availability
        /// check: a clone is a new class and competes with every name of the workspace.
        /// </summary>
        [Fact]
        public void CloneDialog_ChecksTheName()
        {
            CoreHubFixture.Initialize(nameof(CloneDialog_ChecksTheName));

            var fragment = new ClassCloneFormFragment(null!);

            Assert.IsType<ControlDataFormItemInputUnique>(fragment.ClassName);
            Assert.Contains(fragment.ClassName, Items(fragment));
            Assert.NotNull(fragment.ClassName.ServiceFactory);
        }

        /// <summary>
        /// The workspace binding the class-keyed dialogs need answers nothing without a
        /// request rather than failing, so a dialog rendered outside a request still renders.
        /// </summary>
        [Fact]
        public void WorkspaceKeyOfClass_AnswersNothingWithoutARequest()
        {
            CoreHubFixture.Initialize(nameof(WorkspaceKeyOfClass_AnswersNothingWithoutARequest));

            var bindings = typeof(ClassEditFormFragment).Assembly.GetType("KleeneStar.Core.WebFragment.Class.ClassFormBindings");

            Assert.NotNull(bindings);

            var method = bindings!.GetMethod("WorkspaceKeyOfClass", BindingFlags.Public | BindingFlags.Static);

            Assert.NotNull(method);

            var result = Assert.IsAssignableFrom<IEnumerable<KeyValuePair<string, string>>>(method!.Invoke(null, [null]));

            Assert.Empty(result);
        }
    }
}
