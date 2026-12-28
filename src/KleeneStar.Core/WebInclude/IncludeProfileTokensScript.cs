using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebInclude;

namespace KleeneStar.Core.WebInclude
{
    /// <summary>
    /// The script that shows the secret of a new personal access token in full, with a button
    /// that copies it, and brings the list of the tokens up to date behind the open dialog.
    /// </summary>
    [Asset("/assets/js/kleenestar.core.profile.tokens.js")]
    public sealed class IncludeProfileTokensScript : IInclude
    {
    }
}
