using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebInclude;

namespace KleeneStar.Core.WebInclude
{
    /// <summary>
    /// The script that draws the reports tab of an insight: it loads the picked report from the
    /// insight's reports endpoint and draws it with the framework's chart control. It is scoped
    /// to the insight page, the only page that carries the reports tab.
    /// </summary>
    [Asset("/assets/js/kleenestar.core.choice.js")]
    [Asset("/assets/js/kleenestar.core.insight.reports.js")]
    [Scope<global::KleeneStar.Core.WWW.Insight._insightid_.Index>]
    public sealed class IncludeInsightReportsScript : IInclude
    {
    }
}
