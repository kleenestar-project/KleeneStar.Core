using KleeneStar.Core.WebIdentity;
using KleeneStar.Model.Entities;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WebApproval
{
    /// <summary>
    /// The head of the unit the applicant belongs to, or of the unit a field of the object names
    /// (<see cref="Responsibility"/>).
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
        /// Determines whether a field can name the unit that is asked instead of the applicant's.
        /// </summary>
        /// <param name="field">The field.</param>
        /// <returns><see langword="true"/> when it can.</returns>
        public bool AcceptsField(Field field)
        {
            return Responsibility.NamesUnit(field);
        }

        /// <summary>
        /// Determines the head of the unit.
        /// </summary>
        /// <param name="context">What is to be approved, and for whom.</param>
        /// <returns>The accounts and groups, or why there are none.</returns>
        public ApproverResolution Resolve(ApproverContext context)
        {
            return Responsibility.Approvers(context, OrganizationResponsibility.Head);
        }
    }
}
