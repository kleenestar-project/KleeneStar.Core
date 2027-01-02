using WebExpress.WebCore.WebIcon;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WebWorkflow.PostFunctions
{
    /// <summary>
    /// Marks the transition a requester takes in the customer portal to confirm what was done.
    /// </summary>
    /// <remarks>
    /// The portal offers the transition under its own name as long as the request is in the state
    /// it starts from. Which state means "done" in the eyes of the requester is thereby part of
    /// the workflow, never read out of the name of a state. The mark itself changes nothing.
    /// </remarks>
    public sealed class PortalAcceptPostFunction : IWorkflowPostFunction
    {
        /// <summary>
        /// The key as a transition stores it.
        /// </summary>
        public const string RuleKey = "portal.accept";

        /// <summary>
        /// Gets the key.
        /// </summary>
        public string Key => RuleKey;

        /// <summary>
        /// Gets the name.
        /// </summary>
        public string Label => "kleenestar.core:workflow.rule.portal.accept.label";

        /// <summary>
        /// Gets what it is for.
        /// </summary>
        public string Description => "kleenestar.core:workflow.rule.portal.accept.description";

        /// <summary>
        /// Gets the icon.
        /// </summary>
        public IIcon Icon => new IconCheck();

        /// <summary>
        /// Gets the place in the list of post functions.
        /// </summary>
        public int Order => 50;

        /// <summary>
        /// Does nothing: the mark is read by the portal.
        /// </summary>
        /// <param name="context">The move.</param>
        public void Execute(WorkflowRuleContext context)
        {
        }
    }

    /// <summary>
    /// Marks the transition a requester takes in the customer portal to say that something is
    /// still open.
    /// </summary>
    /// <remarks>
    /// The counterpart of <see cref="PortalAcceptPostFunction"/>; the portal asks for a reason and
    /// writes it into the discussion.
    /// </remarks>
    public sealed class PortalRejectPostFunction : IWorkflowPostFunction
    {
        /// <summary>
        /// The key as a transition stores it.
        /// </summary>
        public const string RuleKey = "portal.reject";

        /// <summary>
        /// Gets the key.
        /// </summary>
        public string Key => RuleKey;

        /// <summary>
        /// Gets the name.
        /// </summary>
        public string Label => "kleenestar.core:workflow.rule.portal.reject.label";

        /// <summary>
        /// Gets what it is for.
        /// </summary>
        public string Description => "kleenestar.core:workflow.rule.portal.reject.description";

        /// <summary>
        /// Gets the icon.
        /// </summary>
        public IIcon Icon => new IconTriangleExclamation();

        /// <summary>
        /// Gets the place in the list of post functions.
        /// </summary>
        public int Order => 60;

        /// <summary>
        /// Does nothing: the mark is read by the portal.
        /// </summary>
        /// <param name="context">The move.</param>
        public void Execute(WorkflowRuleContext context)
        {
        }
    }
}
