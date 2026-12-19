using WebExpress.WebApp.WebData;
using WebExpress.WebApp.WebFragment;
using WebExpress.WebApp.WebMessageQueue;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;

namespace KleeneStar.Core.WebFragment.Object.Issues
{
    /// <summary>
    /// Provides the scrum team workload of the active sprint — the people working in the
    /// sprint with the story points committed to each and the share already completed —
    /// rendered inside the sprint overview (<see cref="IssueTabScrumSprintFragment"/>), in
    /// the open area at the end of its header and of its folded line. The fragment IS the
    /// scrum team control — it derives from <see cref="FragmentControlDataScrumTeam"/> and
    /// registers in <see cref="SectionScrumSprintPrimary"/>, the section the sprint overview
    /// collects its open area from, scoped to the overview's fragment class. Its data comes
    /// from the sprint team endpoint; like the overview it is shared by both panes of the
    /// switch.
    /// </summary>
    [Section<SectionScrumSprintPrimary>]
    [Scope<IssueTabScrumSprintFragment>]
    [Order(0)]
    [Cache]
    public sealed class IssueTabScrumSprintTeamFragment : FragmentControlDataScrumTeam
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public IssueTabScrumSprintTeamFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            ServiceFactory = _ => DataServiceDescriptor.Data(CoreHub.GetUri<WWW.Api._1_.Objects._workspacekey_.ScrumSprintTeam>().ToString())
                // a change of any object - an assignee, an estimate, a card moved, by anybody -
                // reads the figures again
                .WithDomain(DataChangedNotifier.DomainName(typeof(Model.Entities.Object)));
        }
    }
}
