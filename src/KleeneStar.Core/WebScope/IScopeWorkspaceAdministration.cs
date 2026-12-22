using WebExpress.WebCore.WebScope;

namespace KleeneStar.Core.WebScope
{
    /// <summary>
    /// Marker of a page of a workspace's administration an add-on contributes (the automation
    /// rules, the integrations). A page implementing it (and naming it in a <c>Scope</c>
    /// attribute) is given the chrome the core's administration pages of a workspace carry -
    /// the classes, the templates: the workspace header and icon of the sidebar and the
    /// workspace settings toolbar.
    /// </summary>
    /// <remarks>
    /// The fragments of the core name the core's pages one by one, and a plugin page is no type
    /// the core can name. The interface is the name both can, as
    /// <see cref="IScopeObjectKindOverview"/> is for the overview of an object kind. The page
    /// sits beneath a workspace key segment, so the shared fragments find their workspace; it
    /// refuses a caller itself.
    /// </remarks>
    public interface IScopeWorkspaceAdministration : IScope
    {
    }
}
