using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebInclude;

namespace KleeneStar.Core.WebInclude
{
    /// <summary>
    /// Includes the download links of the object tables (<c>wx-kleenestar-table-export</c>),
    /// which complete the export address with the query the table shows.
    /// </summary>
    [Asset("/assets/js/kleenestar.core.table.export.js")]
    public sealed class IncludeTableExportScript : IInclude
    {
    }
}
