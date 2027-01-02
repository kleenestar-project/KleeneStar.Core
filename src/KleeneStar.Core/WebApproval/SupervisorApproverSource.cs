using KleeneStar.Core.WebIdentity;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WebApproval
{
    /// <summary>
    /// The line manager of the applicant, read from the employee directory
    /// (<see cref="EmployeeDirectory"/>): the employee record linked to the applicant's account
    /// names the manager.
    /// </summary>
    public sealed class SupervisorApproverSource : IApproverSource
    {
        /// <summary>
        /// The key a policy names the source by.
        /// </summary>
        public const string SourceKey = "supervisor";

        /// <summary>
        /// Gets the key a policy names the source by.
        /// </summary>
        public string Key => SourceKey;

        /// <summary>
        /// Gets the internationalization key of the name.
        /// </summary>
        public string Label => "kleenestar.core:approval.source.supervisor.label";

        /// <summary>
        /// Gets the internationalization key of the sentence that says who is determined.
        /// </summary>
        public string Description => "kleenestar.core:approval.source.supervisor.description";

        /// <summary>
        /// Gets the icon shown beside the name.
        /// </summary>
        public IIcon Icon => new IconSitemap();

        /// <summary>
        /// Gets the place among the sources offered.
        /// </summary>
        public int Order => 10;

        /// <summary>
        /// Determines the line manager of the applicant.
        /// </summary>
        /// <param name="context">What is to be approved, and for whom.</param>
        /// <returns>The manager, or why there is none.</returns>
        public ApproverResolution Resolve(ApproverContext context)
        {
            var supervisor = EmployeeDirectory.FindSupervisor(context.ApplicantId);

            return supervisor.Identity is null
                ? ApproverResolution.Undetermined(supervisor.Problem)
                : ApproverResolution.Of(supervisor.Identity.Id);
        }
    }
}
