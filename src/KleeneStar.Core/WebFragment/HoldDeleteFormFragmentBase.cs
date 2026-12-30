using KleeneStar.Core.WebControl;
using WebExpress.WebApp.WebFragment;
using WebExpress.WebCore.WebFragment;

namespace KleeneStar.Core.WebFragment
{
    /// <summary>
    /// The base of the dialogs that delete one record and are confirmed by holding the button.
    /// </summary>
    /// <remarks>
    /// The endpoint names the record and says what goes with it
    /// (<see cref="WebRestApi.DeletePrompt"/>): a dialog shows nothing of the form's own content.
    /// Where a deletion takes many records along - a workspace, a class - the name is typed
    /// instead, and the dialog keeps the framework's base.
    /// </remarks>
    public abstract class HoldDeleteFormFragmentBase : FragmentControlDataFormDelete
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        protected HoldDeleteFormFragmentBase(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            Remove(Content);
            RemoveButton(Submit);
            AddPrimaryButton(new HoldSubmitButton());
        }
    }
}
