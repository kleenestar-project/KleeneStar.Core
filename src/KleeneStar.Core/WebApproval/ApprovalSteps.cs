using Group = KleeneStar.Model.Entities.Group;
using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebQuickfilter;
using KleeneStar.Model.Entities;
using ObjectEntity = KleeneStar.Model.Entities.Object;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WebApproval
{
    /// <summary>
    /// How many approvers of a step have to agree.
    /// </summary>
    public enum ApprovalMode
    {
        /// <summary>One approver.</summary>
        Any,

        /// <summary>Every named account, and one member of every named group.</summary>
        All,

        /// <summary>A number of distinct approvers.</summary>
        Quorum
    }

    /// <summary>
    /// A step of an approval as it was resolved when the approval was requested.
    /// </summary>
    public sealed class ApprovalStep
    {
        /// <summary>Gets or sets the name.</summary>
        public string Name { get; set; }

        /// <summary>Gets or sets how many approvers have to agree.</summary>
        public ApprovalMode Mode { get; set; }

        /// <summary>Gets or sets the number of approvers a quorum needs.</summary>
        public int Quorum { get; set; } = 1;

        /// <summary>Gets or sets the accounts that decide.</summary>
        public List<Guid> Identities { get; set; } = [];

        /// <summary>Gets or sets the groups whose members decide.</summary>
        public List<Guid> Groups { get; set; } = [];

        /// <summary>Gets or sets the approvers as written, for display.</summary>
        public string Approvers { get; set; }

        /// <summary>Gets or sets the hours the step may take before it is overdue, or <c>null</c>.</summary>
        public int? DueHours { get; set; }

        /// <summary>Gets or sets whether the step applies to the object; a step whose condition
        /// did not hold is passed over.</summary>
        public bool Applies { get; set; } = true;

        /// <summary>Gets or sets whether an approver could not be determined, so that the
        /// reviewers of the step decide instead.</summary>
        public bool Review { get; set; }

        /// <summary>Gets or sets the i18n keys of the reasons the step went to its reviewers.</summary>
        public List<string> ReviewReasons { get; set; } = [];
    }

    /// <summary>
    /// Reads, checks and resolves the steps of an approval policy, and stores the resolved steps
    /// with an approval.
    /// </summary>
    /// <remarks>
    /// A line reads <c>&lt;name&gt;: &lt;any | all | n of&gt; &lt;approvers&gt; [else &lt;approvers&gt;] [if &lt;WQL&gt;] [within &lt;hours&gt;h]</c>;
    /// approvers are user names or e-mail addresses, <c>group:&lt;name&gt;</c> and
    /// <c>@&lt;source&gt;</c> (<see cref="ApproverReference"/>), separated by commas. Blank lines and lines starting with <c>#</c>
    /// are ignored.
    /// <para>
    /// A source determines the approver when the approval is requested
    /// (<see cref="IApproverSource"/>; <c>@supervisor</c> is the head of the applicant's unit).
    /// A step naming one also names its reviewers after <c>else</c>: they decide when nobody
    /// could be determined beyond doubt. Without a source there is no <c>else</c>, and the words
    /// belong to the name of an approver.
    /// </para>
    /// </remarks>
    public static partial class ApprovalSteps
    {
        private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

        [GeneratedRegex(@"^(?<name>[^:]+):\s*(?<mode>any|all|(?<n>\d+)\s+of)\s+(?<rest>.+)$", RegexOptions.IgnoreCase)]
        private static partial Regex LineRegex();

        [GeneratedRegex(@"\s+within\s+(?<hours>\d+)\s*h\s*$", RegexOptions.IgnoreCase)]
        private static partial Regex WithinRegex();

        [GeneratedRegex(@"\s+if\s+(?<condition>.+)$", RegexOptions.IgnoreCase)]
        private static partial Regex IfRegex();

        [GeneratedRegex(@"\s+else\s+(?<fallback>.+)$", RegexOptions.IgnoreCase)]
        private static partial Regex ElseRegex();

        /// <summary>
        /// What a source of an approver is written with.
        /// </summary>
        public const char SourcePrefix = '@';

        /// <summary>
        /// A step as written in a policy, before its approvers and its condition are resolved.
        /// </summary>
        /// <param name="Number">The line number.</param>
        /// <param name="Name">The name.</param>
        /// <param name="Mode">The mode.</param>
        /// <param name="Quorum">The quorum.</param>
        /// <param name="Approvers">The approvers as written.</param>
        /// <param name="Condition">The WQL condition, or <see langword="null"/>.</param>
        /// <param name="DueHours">The hours, or <see langword="null"/>.</param>
        public sealed record Definition(int Number, string Name, ApprovalMode Mode, int Quorum, IReadOnlyList<string> Approvers, string Condition, int? DueHours)
        {
            /// <summary>
            /// Gets the reviewers as written: who decides when an approver cannot be determined.
            /// </summary>
            public IReadOnlyList<string> Reviewers { get; init; } = [];
        }

        /// <summary>
        /// Reads the steps of a policy.
        /// </summary>
        /// <param name="script">The steps, one per line.</param>
        /// <param name="problems">The lines that could not be read.</param>
        /// <returns>The steps that could.</returns>
        public static IReadOnlyList<Definition> Parse(string script, List<string> problems = null)
        {
            var steps = new List<Definition>();
            var lines = (script ?? string.Empty).Replace("\r\n", "\n").Split('\n');

            for (var index = 0; index < lines.Length; index++)
            {
                var line = lines[index].Trim();

                if (line.Length == 0 || line.StartsWith('#'))
                {
                    continue;
                }

                var match = LineRegex().Match(line);

                if (!match.Success)
                {
                    problems?.Add($"Line {index + 1}: write the step as 'name: any|all|n of approvers [if WQL] [within hours h]'.");
                    continue;
                }

                var rest = match.Groups["rest"].Value.Trim();
                int? due = null;
                string condition = null;

                if (WithinRegex().Match(rest) is { Success: true } within)
                {
                    due = int.Parse(within.Groups["hours"].Value, CultureInfo.InvariantCulture);
                    rest = rest[..within.Index].Trim();
                }

                if (IfRegex().Match(rest) is { Success: true } @if)
                {
                    condition = @if.Groups["condition"].Value.Trim();
                    rest = rest[..@if.Index].Trim();
                }

                string[] reviewers = [];

                // the name of a group may hold the word; only a step that determines somebody has reviewers
                if (ElseRegex().Match(rest) is { Success: true } @else && Names(rest[..@else.Index]).Any(IsSource))
                {
                    reviewers = Names(@else.Groups["fallback"].Value);
                    rest = rest[..@else.Index].Trim();
                }

                var mode = match.Groups["n"].Success
                    ? ApprovalMode.Quorum
                    : string.Equals(match.Groups["mode"].Value, "all", StringComparison.OrdinalIgnoreCase) ? ApprovalMode.All : ApprovalMode.Any;
                var quorum = match.Groups["n"].Success ? int.Parse(match.Groups["n"].Value, CultureInfo.InvariantCulture) : 1;

                steps.Add(new Definition(index + 1, match.Groups["name"].Value.Trim(), mode, quorum, Names(rest), condition, due) { Reviewers = reviewers });
            }

            return steps;

            static string[] Names(string list) => list.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }

        /// <summary>
        /// Checks the steps of a policy: every line readable, every approver known, every
        /// condition valid WQL, every quorum reachable.
        /// </summary>
        /// <param name="script">The steps.</param>
        /// <param name="classId">The class whose fields the steps may name, or
        /// <see langword="null"/> to leave these unchecked.</param>
        /// <returns>The problems; empty when the steps are valid.</returns>
        public static IReadOnlyList<string> Validate(string script, Guid? classId = null)
        {
            var problems = new List<string>();
            var steps = Parse(script, problems);

            if (steps.Count == 0 && problems.Count == 0)
            {
                problems.Add("The policy needs at least one step.");
            }

            foreach (var step in steps)
            {
                if (step.Approvers.Count == 0)
                {
                    problems.Add($"Line {step.Number}: name the approvers.");
                }

                foreach (var approver in step.Approvers.Concat(step.Reviewers).Where(x => ResolveApprover(x) is null))
                {
                    problems.Add($"Line {step.Number}: unknown approver '{approver}'.");
                }

                problems.AddRange(step.Approvers.Where(IsSource).SelectMany(x => ValidateSource(ApproverReference.Parse(x), classId)).Select(x => $"Line {step.Number}: {x}"));

                // somebody has to decide when nobody can be determined; an approval nobody can
                // decide would wait forever
                if (step.Approvers.Any(IsSource) && step.Reviewers.Count == 0)
                {
                    problems.Add($"Line {step.Number}: name after 'else' who decides when nobody can be determined.");
                }

                if (step.Reviewers.Any(IsSource))
                {
                    problems.Add($"Line {step.Number}: the reviewers after 'else' are accounts and groups.");
                }

                if (step.Mode == ApprovalMode.Quorum && step.Quorum < 1)
                {
                    problems.Add($"Line {step.Number}: a quorum needs at least one approver.");
                }

                // a quorum of named accounts alone can be checked; a group may grow
                if (step.Mode == ApprovalMode.Quorum && step.Approvers.All(x => !IsGroup(x) && !IsSource(x)) && step.Quorum > step.Approvers.Count)
                {
                    problems.Add($"Line {step.Number}: {step.Quorum} approvals cannot be reached by {step.Approvers.Count} accounts.");
                }

                if (step.Condition is not null && !WqlFilter.TryValidate<ObjectEntity>(step.Condition, out var error))
                {
                    problems.Add($"Line {step.Number}: the condition is not valid WQL: {error}");
                }

                if (step.DueHours is 0)
                {
                    problems.Add($"Line {step.Number}: a step needs at least an hour.");
                }
            }

            return problems;
        }

        /// <summary>
        /// Checks what a step asks a source for.
        /// </summary>
        /// <param name="reference">The source as written.</param>
        /// <param name="classId">The class whose fields it may name, or <see langword="null"/>.</param>
        /// <returns>The problems.</returns>
        private static IEnumerable<string> ValidateSource(ApproverReference reference, Guid? classId)
        {
            // a source nobody offers is told as an unknown approver
            if (CoreHub.ApproverSourceManager.Get(reference.Key) is not { } source)
            {
                yield break;
            }

            var offered = source.Arguments;

            if (offered is null && reference.Argument is not null)
            {
                yield return $"'@{reference.Key}' takes no addition '{reference.Argument}'.";
            }
            else if (offered is not null && string.IsNullOrEmpty(reference.Argument))
            {
                yield return $"say after '@{reference.Key}:' what is meant.";
            }
            else if (offered is not null && !offered.Contains(reference.Argument, StringComparer.OrdinalIgnoreCase))
            {
                yield return $"no organization names who is responsible for '{reference.Argument}'.";
            }

            if (reference.Field is not null && (reference.Field.Length == 0 || classId is Guid id && (FieldIn(id, reference.Field) is not { } field || !source.AcceptsField(field))))
            {
                yield return $"the class has no field '{reference.Field}' that can name an account or a unit.";
            }
        }

        /// <summary>
        /// Returns the field of a class a step names: by its name, else by the name WQL writes it
        /// with, which carries no blanks.
        /// </summary>
        /// <param name="classId">The class.</param>
        /// <param name="name">The name as written.</param>
        /// <returns>The field, or <see langword="null"/> when there is none or not just one.</returns>
        private static Field FieldIn(Guid classId, string name)
        {
            var fields = ClassFields.Active(classId);
            var named = fields.Where(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)).ToList();

            if (named.Count == 0)
            {
                named = [.. fields.Where(x => string.Equals(ObjectFieldAttributes.NameOf(x.Name), name, StringComparison.OrdinalIgnoreCase))];
            }

            return named.Count == 1 ? named[0] : null;
        }

        /// <summary>
        /// Returns the fields that say whose approver is determined. An approval stands for them
        /// whether or not the policy calls them decisive: it would otherwise be given by the head
        /// of one unit and used for another.
        /// </summary>
        /// <param name="script">The steps.</param>
        /// <param name="classId">The class of the object.</param>
        /// <returns>The fields, each once.</returns>
        public static IReadOnlyList<Field> FieldsOf(string script, Guid classId)
        {
            return [.. Parse(script)
                .SelectMany(x => x.Approvers)
                .Where(IsSource)
                .Select(x => ApproverReference.Parse(x).Field)
                .Where(x => !string.IsNullOrEmpty(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(x => FieldIn(classId, x))
                .Where(x => x is not null)
                .DistinctBy(x => x.Id)];
        }

        /// <summary>
        /// Resolves the steps of a policy for an object: the approvers to their ids, the
        /// conditions against the object as it is now.
        /// </summary>
        /// <param name="script">The steps.</param>
        /// <param name="object">The object to approve.</param>
        /// <param name="requesterId">The account requesting the approval.</param>
        /// <param name="allowSelfApproval">Whether the applicant may decide as well. Without it
        /// an approver determined to be the applicant counts as not determined.</param>
        /// <returns>The resolved steps.</returns>
        public static List<ApprovalStep> Resolve(string script, ObjectEntity @object, Guid requesterId = default, bool allowSelfApproval = false)
        {
            var applicantId = ApplicantOf(@object, requesterId);
            var context = new ApproverContext(@object, applicantId, requesterId)
            {
                Excluded = allowSelfApproval ? [] : [.. new[] { applicantId, requesterId }.Where(x => x != Guid.Empty).Distinct()]
            };

            return [.. Parse(script).Select(step =>
            {
                var resolved = new ApprovalStep
                {
                    Name = step.Name,
                    Mode = step.Mode,
                    Quorum = step.Quorum,
                    Approvers = string.Join(", ", step.Approvers),
                    DueHours = step.DueHours,
                    Applies = Holds(step.Condition, @object)
                };

                foreach (var approver in step.Approvers)
                {
                    if (!IsSource(approver))
                    {
                        Assign(resolved, ResolveApprover(approver));
                    }
                    else if (resolved.Applies)
                    {
                        Determine(resolved, ApproverReference.Parse(approver), context, allowSelfApproval);
                    }
                }

                if (resolved.Review)
                {
                    resolved.Approvers = string.Join(", ", step.Approvers.Where(x => !IsSource(x)).Concat(step.Reviewers));

                    foreach (var reviewer in step.Reviewers)
                    {
                        Assign(resolved, ResolveApprover(reviewer));
                    }
                }

                return resolved;
            })];
        }

        /// <summary>
        /// Returns the account a request is made for: the one that created the object, else the
        /// one requesting the approval - a rule requests approvals for what others created.
        /// </summary>
        /// <param name="object">The object.</param>
        /// <param name="requesterId">The account requesting the approval.</param>
        /// <returns>The account, or <see cref="Guid.Empty"/> when nobody is known.</returns>
        public static Guid ApplicantOf(ObjectEntity @object, Guid requesterId)
        {
            return @object?.CreatorId is Guid creatorId && creatorId != Guid.Empty ? creatorId : requesterId;
        }

        /// <summary>
        /// Adds an approver to a resolved step.
        /// </summary>
        /// <param name="step">The step.</param>
        /// <param name="approver">The <see cref="Group"/> or <see cref="Identity"/>.</param>
        private static void Assign(ApprovalStep step, object approver)
        {
            switch (approver)
            {
                case Group group when !step.Groups.Contains(group.Id):
                    step.Groups.Add(group.Id);
                    break;
                case Identity identity when !step.Identities.Contains(identity.Id):
                    step.Identities.Add(identity.Id);
                    break;
            }
        }

        /// <summary>
        /// Asks a source who approves and adds the answer to a resolved step, or marks the step
        /// for its reviewers.
        /// </summary>
        /// <param name="step">The step.</param>
        /// <param name="reference">The source as written, and what it is asked.</param>
        /// <param name="context">What is to be approved, and for whom.</param>
        /// <param name="allowSelfApproval">Whether the applicant may decide as well.</param>
        private static void Determine(ApprovalStep step, ApproverReference reference, ApproverContext context, bool allowSelfApproval)
        {
            ApproverResolution resolution;

            try
            {
                // none when its plugin is gone
                var source = CoreHub.ApproverSourceManager.Get(reference.Key);
                var field = reference.Field is null ? null : FieldIn(context.Object.ClassId, reference.Field);

                // a renamed or removed field is not replaced by the applicant: that would ask
                // somebody else than the policy means
                resolution = source is not null && reference.Field is not null && (field is null || !source.AcceptsField(field))
                    ? ApproverResolution.Undetermined("kleenestar.core:approval.review.field")
                    : source?.Resolve(context with { Argument = reference.Argument, Field = field });
            }
            catch (Exception ex)
            {
                // a source that fails determines nobody; the reviewers decide
                CoreHub.HttpServerContext?.Log?.Exception(ex);
                resolution = null;
            }

            var problem = resolution is null ? "kleenestar.core:approval.review.source" : resolution.Problem;
            var identities = resolution?.Identities
                .Where(x => CoreHub.IdentityManager.GetIdentity(x) is { State: IdentityState.Active })
                .Distinct()
                .ToList() ?? [];
            var groups = resolution?.Groups.Where(x => CoreHub.GroupManager.GetGroup(x) is not null).Distinct().ToList() ?? [];

            if (problem is null && identities.Count == 0 && groups.Count == 0)
            {
                problem = "kleenestar.core:approval.review.nobody";
            }

            // whoever may not decide is no approver: the request would wait for somebody who
            // never can
            if (problem is null && !allowSelfApproval && groups.Count == 0 && identities.All(x => x == context.ApplicantId || x == context.RequesterId))
            {
                problem = "kleenestar.core:approval.review.self";
            }

            if (problem is not null)
            {
                step.Review = true;
                step.ReviewReasons.Add(problem);

                return;
            }

            step.Identities.AddRange(identities.Except(step.Identities));
            step.Groups.AddRange(groups.Except(step.Groups));
        }

        /// <summary>
        /// Reads the steps an approval was requested with.
        /// </summary>
        /// <param name="approval">The approval.</param>
        /// <returns>The steps.</returns>
        public static List<ApprovalStep> Of(Approval approval)
        {
            if (string.IsNullOrWhiteSpace(approval?.Steps))
            {
                return [];
            }

            try
            {
                return JsonSerializer.Deserialize<List<ApprovalStep>>(approval.Steps, JsonOptions) ?? [];
            }
            catch (JsonException)
            {
                return [];
            }
        }

        /// <summary>
        /// Writes resolved steps for storing with an approval.
        /// </summary>
        /// <param name="steps">The steps.</param>
        /// <returns>The JSON.</returns>
        public static string Serialize(IEnumerable<ApprovalStep> steps)
        {
            return JsonSerializer.Serialize(steps, JsonOptions);
        }

        /// <summary>
        /// Resolves an approver as written: <c>group:&lt;name&gt;</c> to a group,
        /// <c>@&lt;source&gt;</c> to the source that determines somebody, anything else to an
        /// active account.
        /// </summary>
        /// <param name="text">The approver.</param>
        /// <returns>The <see cref="Group"/>, <see cref="IApproverSource"/> or
        /// <see cref="Identity"/>, or <see langword="null"/>.</returns>
        public static object ResolveApprover(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            if (IsGroup(text))
            {
                var name = text.Trim()["group:".Length..].Trim();

                return CoreHub.GroupManager
                    .GetGroups(new Query<Group>())
                    .FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
            }

            return IsSource(text)
                ? CoreHub.ApproverSourceManager.Get(ApproverReference.Parse(text).Key)
                : IdentityResolver.Resolve(text.Trim());
        }

        /// <summary>
        /// Determines whether an approver as written is determined by a source.
        /// </summary>
        /// <param name="text">The approver.</param>
        /// <returns><see langword="true"/> for <c>@&lt;source&gt;</c>.</returns>
        public static bool IsSource(string text)
        {
            return text.Trim().StartsWith(SourcePrefix);
        }

        /// <summary>
        /// Determines whether an approver as written names a group.
        /// </summary>
        /// <param name="text">The approver.</param>
        /// <returns><see langword="true"/> for <c>group:&lt;name&gt;</c>.</returns>
        private static bool IsGroup(string text)
        {
            return text.Trim().StartsWith("group:", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Evaluates a step's condition against the object.
        /// </summary>
        /// <param name="condition">The WQL condition, or <see langword="null"/>.</param>
        /// <param name="object">The object.</param>
        /// <returns><see langword="true"/> when the step applies.</returns>
        private static bool Holds(string condition, ObjectEntity @object)
        {
            if (string.IsNullOrWhiteSpace(condition))
            {
                return true;
            }

            try
            {
                return WqlFilter.Apply(condition, [@object]).Any();
            }
            catch (Exception)
            {
                // a condition that stopped compiling asks for the approval rather than waiving it
                return true;
            }
        }
    }
}
