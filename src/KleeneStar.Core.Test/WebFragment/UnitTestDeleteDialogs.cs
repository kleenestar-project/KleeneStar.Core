using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebFragment;
using KleeneStar.Core.WebFragment.Class;
using KleeneStar.Core.WebFragment.Workspace;
using KleeneStar.Core.WebRestApi;
using WebExpress.WebApp.WebFragment;
using WebExpress.WebUI.WebControl;

namespace KleeneStar.Core.Test.WebFragment
{
    /// <summary>
    /// Tests how the dialogs that delete a record are confirmed.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestDeleteDialogs
    {
        /// <summary>
        /// Tests that a deletion is confirmed by holding the button. Only a workspace and a class,
        /// which take all their objects along, are confirmed by typing.
        /// </summary>
        [Fact]
        public void DeletionsAreConfirmedByHolding()
        {
            // act
            var typed = typeof(CoreHub).Assembly.GetTypes()
                .Where(x => !x.IsAbstract && typeof(FragmentControlDataFormDelete).IsAssignableFrom(x))
                .Where(x => !typeof(HoldDeleteFormFragmentBase).IsAssignableFrom(x))
                .Select(x => x.Name)
                .Order();

            // validation
            Assert.Equal([nameof(ClassDeleteFormFragment), nameof(WorkspaceDeleteFormFragment)], typed);
        }

        /// <summary>
        /// Tests that the button is the framework's hold button, still submits its form and works
        /// again after a refusal.
        /// </summary>
        [Fact]
        public void ButtonSubmitsAfterBeingHeld()
        {
            // act
            var html = new HoldSubmitButton().Render(new RenderControlFormContext(null, null, null, null), null).ToString();

            // validation
            Assert.Contains("wx-webui-button-hold", html);
            Assert.Contains("data-repeatable=\"true\"", html);
            Assert.Contains("type=\"submit\"", html);
            Assert.Contains("btn-danger", html);
        }

        /// <summary>
        /// Tests that the question names the record and its consequence, and that a name is never
        /// markup: the dialog inserts the text as it is.
        /// </summary>
        [Fact]
        public void QuestionNamesTheRecordAsText()
        {
            // arrange
            CoreHubFixture.Initialize(nameof(QuestionNamesTheRecordAsText));

            // act
            var text = DeletePrompt.Text(null, "<b>A & B</b>", "<i>Consequence</i>");

            // validation
            Assert.DoesNotContain("<", text);
            Assert.Contains("&lt;i&gt;Consequence&lt;/i&gt;", text);
        }
    }
}
