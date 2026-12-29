using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebElevation;

namespace KleeneStar.Core.WebIdentity
{
    /// <summary>
    /// Setting up, moving or removing one's own second factor, and renewing its recovery codes.
    /// Confirmed with the password, or with a code once the account has a second factor, so an
    /// unattended browser is not enough to take the account over.
    /// </summary>
    [Name("kleenestar.core:secondfactor.action.manage.name")]
    [Description("kleenestar.core:secondfactor.action.manage.description")]
    [Assurance(ElevationAssurance.Credential)]
    [SingleUse]
    public sealed class ManageSecondFactorAction : IPrivilegedAction
    {
    }
}
