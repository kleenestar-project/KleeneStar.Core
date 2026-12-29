using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebInclude;

namespace KleeneStar.Core.WebInclude
{
    /// <summary>
    /// Adds the scripts of the second factor to the pages: the dialog, the question of the
    /// sign-in, and the card of the profile.
    /// </summary>
    [Asset("/assets/js/kleenestar.core.secondfactor.dialog.js")]
    [Asset("/assets/js/kleenestar.core.secondfactor.js")]
    [Asset("/assets/js/kleenestar.core.profile.secondfactor.js")]
    public sealed class IncludeSecondFactorScript : IInclude
    {
    }
}
