using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebInclude;

namespace KleeneStar.Core.WebInclude
{
    /// <summary>
    /// Includes inherited field badges and local field presentation editing on form pages.
    /// </summary>
    [Asset("/assets/js/kleenestar.core.form.inheritance.js")]
    [Scope<global::KleeneStar.Core.WWW.Form._formid_.Index>]
    public sealed class IncludeFormInheritanceScript : IInclude
    {
    }
}
