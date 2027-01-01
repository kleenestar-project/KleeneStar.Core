using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebInclude;

namespace KleeneStar.Core.WebInclude
{
    /// <summary>
    /// The script and the stylesheet that close the accessibility gaps of the framework's
    /// controls: keyboard operation, names, focus and contrast (WCAG 2.1 AA).
    /// </summary>
    /// <remarks>
    /// Both are a bridge for older packages of WebExpress. <c>docs/kleenestar.accessibility.md</c>
    /// (<i>The Bridge</i>) names what each part stands in for and when it is removed. The portal
    /// embeds the same two files, because an include belongs to one application.
    /// </remarks>
    [Asset("/assets/css/kleenestar.accessibility.css")]
    [Asset("/assets/js/kleenestar.core.accessibility.js")]
    public sealed class IncludeAccessibility : IInclude
    {
    }
}
