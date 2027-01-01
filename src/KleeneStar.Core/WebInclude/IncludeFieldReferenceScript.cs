using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebInclude;

namespace KleeneStar.Core.WebInclude
{
    /// <summary>
    /// Includes the controls for editing field options, reference filters and reference values.
    /// </summary>
    [Asset("/assets/js/kleenestar.core.choice.js")]
    [Asset("/assets/js/kleenestar.core.field.referencewql.js")]
    [Asset("/assets/js/kleenestar.core.field.referenceselection.js")]
    [Asset("/assets/js/kleenestar.core.field.options.js")]
    [Asset("/assets/js/kleenestar.core.field.referencelevels.js")]
    [Asset("/assets/js/kleenestar.core.field.cascadingreference.js")]
    public sealed class IncludeFieldReferenceScript : IInclude
    {
    }
}
