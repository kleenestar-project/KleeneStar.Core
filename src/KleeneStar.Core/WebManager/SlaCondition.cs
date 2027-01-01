namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// What a search asks about the service level targets of an object.
    /// </summary>
    public enum SlaCondition
    {
        /// <summary>The object is held to a target, however it stands.</summary>
        Any,

        /// <summary>The time of a target is used up and the object is not finished.</summary>
        Breached,

        /// <summary>A target is past its warning threshold and there is still time left.</summary>
        AtRisk,

        /// <summary>The clock of a target is stopped by the state of the object.</summary>
        Paused,

        /// <summary>A target is settled, because the object is finished.</summary>
        Met
    }
}
