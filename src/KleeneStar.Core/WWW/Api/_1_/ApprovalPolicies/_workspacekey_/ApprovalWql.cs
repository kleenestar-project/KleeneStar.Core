using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using WebExpress.WebCore.WebAttribute;

namespace KleeneStar.Core.WWW.Api._1_.ApprovalPolicies._workspacekey_
{
    /// <summary>
    /// The prompt of the WQL search over the approvals of a workspace: the fields of an
    /// approval and the searches the reader ran before.
    /// </summary>
    [Cache]
    public sealed class ApprovalWql : KleeneStarRestApiWqlPrompt<Approval>
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public ApprovalWql()
        {
        }
    }
}
