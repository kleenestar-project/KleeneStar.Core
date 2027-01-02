using System;

namespace KleeneStar.Core.WebApproval
{
    /// <summary>
    /// How a step names a source: <c>@&lt;key&gt;[:&lt;argument&gt;][@&lt;field&gt;]</c>, for
    /// example <c>@supervisor</c>, <c>@responsible:Budget</c> or
    /// <c>@responsible:Budget@CostCenter</c>.
    /// </summary>
    /// <param name="Key">The key of the source.</param>
    /// <param name="Argument">What the source is asked for (<see cref="IApproverSource.Arguments"/>),
    /// or <see langword="null"/>.</param>
    /// <param name="Field">The field of the object that is asked instead of the applicant, or
    /// <see langword="null"/>.</param>
    public sealed record ApproverReference(string Key, string Argument, string Field)
    {
        private const char ArgumentSeparator = ':';

        /// <summary>
        /// Reads the name of a source.
        /// </summary>
        /// <param name="text">The approver as written, with its leading <c>@</c>.</param>
        /// <returns>The parts; one that is written but left blank is empty, not
        /// <see langword="null"/>.</returns>
        public static ApproverReference Parse(string text)
        {
            var (head, field) = Split(text.Trim().TrimStart(ApprovalSteps.SourcePrefix), ApprovalSteps.SourcePrefix);
            var (key, argument) = Split(head, ArgumentSeparator);

            return new ApproverReference(key, argument, field);
        }

        /// <summary>
        /// Writes the name of a source as a step carries it.
        /// </summary>
        /// <returns>The text.</returns>
        public override string ToString()
        {
            return ApprovalSteps.SourcePrefix + Choice + (Field is null ? string.Empty : ApprovalSteps.SourcePrefix + Field);
        }

        /// <summary>
        /// Gets the source with what it is asked for, as the step editor offers it.
        /// </summary>
        public string Choice => Argument is null ? Key : Key + ArgumentSeparator + Argument;

        /// <summary>
        /// Splits a text at the first separator.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="separator">The separator.</param>
        /// <returns>The parts; the second one is <see langword="null"/> without a separator.</returns>
        private static (string First, string Second) Split(string text, char separator)
        {
            var index = text.IndexOf(separator, StringComparison.Ordinal);

            return index < 0 ? (text.Trim(), null) : (text[..index].Trim(), text[(index + 1)..].Trim());
        }
    }
}
