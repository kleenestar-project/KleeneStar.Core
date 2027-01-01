using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebElevation;

namespace KleeneStar.Core.WebIdentity
{
    /// <summary>
    /// Creating a personal access token, for an account that has a second factor. The token acts
    /// without a further sign-in, so it must not be had for less than the sign-in itself: every
    /// token takes a code of its own.
    /// </summary>
    [Name("kleenestar.core:secondfactor.action.token.name")]
    [Description("kleenestar.core:secondfactor.action.token.description")]
    [Assurance(ElevationAssurance.MultiFactor)]
    [SingleUse]
    public sealed class CreateTokenAction : IPrivilegedAction
    {
    }
}
