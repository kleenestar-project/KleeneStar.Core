using WebExpress.WebApp.WebFragment;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WebFragment
{
    /// <summary>
    /// The base of every copy dialog: a form that loads a record and posts it as a new one.
    /// KleeneStar calls the operation a copy throughout; the framework's form it derives from
    /// keeps the wire mode <c>clone</c>, and the submit button takes the copy label and icon
    /// from here.
    /// </summary>
    public abstract class FragmentControlDataFormCopy : FragmentControlDataFormClone
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        /// <param name="id">The control id; null takes the fragment id.</param>
        protected FragmentControlDataFormCopy(IFragmentContext fragmentContext, string id = null)
            : base(fragmentContext, id)
        {
            Submit.Text = _ => "kleenestar.core:copy.label";
            Submit.Icon = _ => new IconCopy();
        }
    }
}
