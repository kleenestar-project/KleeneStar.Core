using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebInclude;

namespace KleeneStar.Core.WebInclude
{
    /// <summary>
    /// Includes the form editor that offers each field only once per form.
    /// </summary>
    [Asset("/assets/js/kleenestar.core.form.editor.js")]
    [Scope<global::KleeneStar.Core.WWW.Form._formid_.Index>]
    public sealed class IncludeFormEditorScript : IInclude
    {
    }
}
