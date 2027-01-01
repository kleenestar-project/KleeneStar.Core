using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebElevation;

namespace KleeneStar.Core.WebIdentity
{
    /// <summary>
    /// An administrator removing the second factor of somebody who lost it. The declared level
    /// is a minimum: an administrator signs with the strongest method they have, and one whose
    /// sign-in belongs to an identity provider can still help.
    /// </summary>
    [Name("kleenestar.core:secondfactor.action.reset.name")]
    [Description("kleenestar.core:secondfactor.action.reset.description")]
    [Assurance(ElevationAssurance.Consent)]
    [SingleUse]
    public sealed class ResetSecondFactorAction : IPrivilegedAction
    {
    }
}
