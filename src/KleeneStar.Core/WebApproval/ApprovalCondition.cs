namespace KleeneStar.Core.WebApproval
{
    /// <summary>
    /// What a search asks about the approvals of an object.
    /// </summary>
    public enum ApprovalCondition
    {
        /// <summary>An approval awaits a decision, whoever has to decide it.</summary>
        Pending,

        /// <summary>An approval awaits the decision of the account.</summary>
        Awaiting,

        /// <summary>The step a pending approval awaits took longer than it may.</summary>
        Overdue,

        /// <summary>The latest approval that was not withdrawn is approved.</summary>
        Approved,

        /// <summary>The latest approval that was not withdrawn is rejected.</summary>
        Rejected,

        /// <summary>The latest approval was withdrawn.</summary>
        Cancelled
    }
}
