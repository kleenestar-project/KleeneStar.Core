using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// The 'copy' entry in the options menu of a row. KleeneStar calls the operation a copy
    /// throughout; the framework's entry it derives from keeps the wire command <c>clone</c>
    /// (the mode the copy dialogs post) and only takes the copy label and icon from here.
    /// </summary>
    public sealed class RestApiOptionCopy : RestApiOptionClone
    {
        /// <summary>
        /// Gets the text.
        /// </summary>
        public override string Text => I18N.Translate(Request, "kleenestar.core:copy.label");

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="request">The request object associated with the current operation.</param>
        public RestApiOptionCopy(IRequest request)
            : base(request)
        {
            Icon = new IconCopy();
        }
    }
}
