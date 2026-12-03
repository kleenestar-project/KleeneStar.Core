using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebInclude;

namespace KleeneStar.Core.WebInclude
{
    /// <summary>
    /// Includes the cell template of the structure rows of the object tables
    /// (<c>kleenestar-structure</c>): folder, group and class rows, which are no records and
    /// therefore not edited in place.
    /// </summary>
    [Asset("/assets/js/kleenestar.core.table.structure.js")]
    public sealed class IncludeTableStructureScript : IInclude
    {
    }
}
