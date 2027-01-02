using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using WebExpress.WebCore.WebIcon;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebApproval
{
    /// <summary>
    /// A way to determine who approves when the approval is requested, instead of naming an
    /// account or a group in the policy. A step names it as <c>@&lt;key&gt;</c>, with what it is
    /// asked for as <c>@&lt;key&gt;:&lt;argument&gt;</c>, and with a field of the object that is
    /// asked instead of the applicant as <c>@&lt;key&gt;@&lt;field&gt;</c>
    /// (<see cref="ApproverReference"/>).
    /// </summary>
    /// <remarks>
    /// Every <b>public sealed</b> class implementing the contract with a public parameterless
    /// constructor is collected by <see cref="WebManager.IApproverSourceManager"/>; the core ships
    /// <see cref="SupervisorApproverSource"/> and <see cref="ResponsibleApproverSource"/>. A source answers for the moment of the request: who
    /// it names is kept with the approval and does not change while it runs. Whoever cannot be
    /// determined beyond doubt is not guessed - the source says why
    /// (<see cref="ApproverResolution.Undetermined"/>), and the step goes to the reviewers its
    /// <c>else</c> names.
    /// </remarks>
    public interface IApproverSource
    {
        /// <summary>
        /// Gets the key a policy names the source by, for example <c>supervisor</c>. Letters,
        /// digits, dots and hyphens; compared ignoring case.
        /// </summary>
        string Key { get; }

        /// <summary>
        /// Gets the internationalization key of the name, for example <em>Line manager</em>.
        /// </summary>
        string Label { get; }

        /// <summary>
        /// Gets the internationalization key of the sentence that says who is determined, and how.
        /// </summary>
        string Description { get; }

        /// <summary>
        /// Gets the icon shown beside the name.
        /// </summary>
        IIcon Icon => null;

        /// <summary>
        /// Gets the place among the sources offered. Lower values come first.
        /// </summary>
        int Order => 100;

        /// <summary>
        /// Gets what the source can be asked for, for example the functions of the organizations;
        /// <see langword="null"/> when it is named by its key alone. A policy asking for something
        /// else is refused when it is saved.
        /// </summary>
        IReadOnlyList<string> Arguments => null;

        /// <summary>
        /// Determines whether a field of the object can be asked instead of the applicant. Its
        /// later change requests the approval again, like that of a decisive field.
        /// </summary>
        /// <param name="field">The field.</param>
        /// <returns><see langword="true"/> when it can; no field unless the source says so.</returns>
        bool AcceptsField(Field field) => false;

        /// <summary>
        /// Determines the approvers for an object.
        /// </summary>
        /// <param name="context">What is to be approved, and for whom.</param>
        /// <returns>The approvers, or why there are none.</returns>
        ApproverResolution Resolve(ApproverContext context);
    }

    /// <summary>
    /// What an approver source is told.
    /// </summary>
    /// <param name="Object">The object to approve.</param>
    /// <param name="ApplicantId">The account the request is made for: the one that created the
    /// object, else the one requesting the approval. <see cref="Guid.Empty"/> when nobody is
    /// known.</param>
    /// <param name="RequesterId">The account requesting the approval, or <see cref="Guid.Empty"/>.</param>
    public sealed record ApproverContext(ObjectEntity Object, Guid ApplicantId, Guid RequesterId)
    {
        /// <summary>
        /// Gets what the source is asked for (<see cref="IApproverSource.Arguments"/>), or
        /// <see langword="null"/>.
        /// </summary>
        public string Argument { get; init; }

        /// <summary>
        /// Gets the field of the object that is asked instead of the applicant, or
        /// <see langword="null"/>.
        /// </summary>
        public Field Field { get; init; }

        /// <summary>
        /// Gets the accounts that may not decide. Naming only these counts as naming nobody, so a
        /// source that knows somebody else names them instead.
        /// </summary>
        public IReadOnlyCollection<Guid> Excluded { get; init; } = [];
    }

    /// <summary>
    /// Whom an approver source determined, or why nobody.
    /// </summary>
    public sealed class ApproverResolution
    {
        /// <summary>
        /// Gets the accounts that decide.
        /// </summary>
        public IReadOnlyList<Guid> Identities { get; private init; } = [];

        /// <summary>
        /// Gets the groups whose members decide.
        /// </summary>
        public IReadOnlyList<Guid> Groups { get; private init; } = [];

        /// <summary>
        /// Gets the internationalization key of the reason nobody could be determined, or
        /// <see langword="null"/>.
        /// </summary>
        public string Problem { get; private init; }

        /// <summary>
        /// Answers the accounts that decide.
        /// </summary>
        /// <param name="identities">The accounts.</param>
        /// <returns>The resolution.</returns>
        public static ApproverResolution Of(params Guid[] identities)
        {
            return new ApproverResolution { Identities = identities ?? [] };
        }

        /// <summary>
        /// Answers the accounts and the groups that decide.
        /// </summary>
        /// <param name="identities">The accounts.</param>
        /// <param name="groups">The groups.</param>
        /// <returns>The resolution.</returns>
        public static ApproverResolution Of(IReadOnlyList<Guid> identities, IReadOnlyList<Guid> groups)
        {
            return new ApproverResolution { Identities = identities ?? [], Groups = groups ?? [] };
        }

        /// <summary>
        /// Answers the groups whose members decide.
        /// </summary>
        /// <param name="groups">The groups.</param>
        /// <returns>The resolution.</returns>
        public static ApproverResolution OfGroups(params Guid[] groups)
        {
            return new ApproverResolution { Groups = groups ?? [] };
        }

        /// <summary>
        /// Answers that nobody could be determined beyond doubt.
        /// </summary>
        /// <param name="problem">The internationalization key of the reason.</param>
        /// <returns>The resolution.</returns>
        public static ApproverResolution Undetermined(string problem)
        {
            return new ApproverResolution { Problem = problem };
        }
    }
}
