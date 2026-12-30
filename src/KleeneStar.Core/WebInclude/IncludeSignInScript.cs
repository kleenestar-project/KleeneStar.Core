using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebInclude;

namespace KleeneStar.Core.WebInclude
{
    /// <summary>
    /// Puts the identity providers in front of a sign-in when the installation accepts no other
    /// (<see cref="WebIdentity.IdentityProviderSignIn"/>).
    /// </summary>
    [Asset("/assets/js/kleenestar.core.signin.js")]
    public sealed class IncludeSignInScript : IInclude
    {
    }
}
