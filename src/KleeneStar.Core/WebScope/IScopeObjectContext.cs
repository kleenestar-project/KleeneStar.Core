using WebExpress.WebCore.WebScope;

namespace KleeneStar.Core.WebScope
{
    /// <summary>
    /// Marker of a page about something that belongs to an object without being the object's
    /// detail page, such as one of its approvals. A page implementing it (and naming it in a
    /// <c>Scope</c> attribute) is given the sidebar the detail pages carry - the workspace header
    /// and icon, the links to the object kinds and the workspace settings toolbar - but none of
    /// the object's cards and dialogs (<see cref="IScopeObjectKindDetail"/>).
    /// </summary>
    /// <remarks>
    /// The shared fragments find the workspace through the object key of the request. A page whose
    /// route names no object adds the key as a parameter while it is processed, once it has made
    /// sure that the caller may read the object.
    /// </remarks>
    public interface IScopeObjectContext : IScope
    {
    }
}
