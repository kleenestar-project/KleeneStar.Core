using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebInclude;

namespace KleeneStar.Core.WebInclude
{
    /// <summary>
    /// Includes <c>Assets/js/kleenestar.core.object.copy.js</c> (<c>kleenestar.core.ObjectCopyPreviewCtrl</c>),
    /// the live preview of the renamed sub-objects in the copy wizard
    /// (<see cref="WebControl.ObjectCopyChildrenPreview"/>).
    /// </summary>
    /// <remarks>
    /// Every page, because the copy wizard opens in a dialog on every object page, and a dialog
    /// brings no scripts of its own. On a page without the preview the script does nothing.
    /// </remarks>
    [Asset("/assets/js/kleenestar.core.object.copy.js")]
    public sealed class IncludeObjectCopyScript : IInclude
    {
    }
}
