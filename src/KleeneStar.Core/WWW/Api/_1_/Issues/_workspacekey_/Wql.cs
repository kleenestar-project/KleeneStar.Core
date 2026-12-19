using KleeneStar.Core.WebRestApi;
using WebExpress.WebCore.WebAttribute;

namespace KleeneStar.Core.WWW.Api._1_.Issues._workspacekey_
{
    /// <summary>
    /// Advanced-search prompt endpoint of the issue overview. The search control
    /// fetches its history and lookahead suggestions from this endpoint while the
    /// query is forwarded to the <see cref="Table"/> endpoint - plain text as <c>q</c>, an
    /// expression as <c>wql</c>, which the table records in the history read back here.
    /// </summary>
    [Cache]
    public sealed class Wql : KleeneStarRestApiObjectWqlPrompt
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Wql()
        {
        }

        /// <summary>
        /// Gets the object kind the prompt queries: issues.
        /// </summary>
        protected override string Kind => Model.Entities.ObjectKind.Issue;
    }
}
