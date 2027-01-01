using System;

namespace KleeneStar.Core.WebPortal
{
    /// <summary>
    /// Where the recipients of a share read the object, when that is not its page in KleeneStar:
    /// an article of a knowledge base is read in the portal, by people without any right on its
    /// workspace.
    /// </summary>
    /// <param name="Label">What a notification calls the object.</param>
    /// <param name="Address">The address of the page.</param>
    /// <param name="MayRead">Determines whether an account reads the object there.</param>
    public sealed record SharePlace(string Label, string Address, Func<Guid, bool> MayRead);
}
