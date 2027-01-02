using System;

namespace KleeneStar.Core.WebWorkflow
{
    /// <summary>
    /// Thrown by a binding post function (<see cref="IWorkflowPostFunction.Binding"/>) that could
    /// not do what the move depends on. The move does not happen, and the person making it reads
    /// the reason.
    /// </summary>
    public sealed class WorkflowRefusedException : Exception
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="reason">Why the move does not happen: an internationalization key, or a
        /// text in the language of the caller.</param>
        public WorkflowRefusedException(string reason)
            : base(reason)
        {
        }
    }
}
