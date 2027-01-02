using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace KleeneStar.Core.WebApproval
{
    /// <summary>
    /// Tells the problems of an approval policy and the refusals of an approval in the reader's
    /// language. They are checked in English (<see cref="ApprovalSteps.Validate"/>, the approval
    /// manager); a sentence unknown here is shown as it is.
    /// </summary>
    public static class ApprovalProblemText
    {
        private const string Prefix = "kleenestar.core:approval.problem.";

        private static readonly (Regex Pattern, string Key)[] Sentences = new (string Pattern, string Key)[]
        {
            // the steps
            (@"write the step as .*", "syntax"),
            (@"The policy needs at least one step\.", "steps"),
            (@"name the approvers\.", "approvers"),
            (@"unknown approver '(.*)'\.", "approver.unknown"),
            (@"'(.*)' takes no addition '(.*)'\.", "approver.argument.needless"),
            (@"say after '(.*)' what is meant\.", "approver.argument.missing"),
            (@"no organization names who is responsible for '(.*)'\.", "approver.argument.unknown"),
            (@"the class has no field '(.*)' that can name an account or a unit\.", "approver.field"),
            (@"name after 'else' who decides when nobody can be determined\.", "reviewers"),
            (@"the reviewers after 'else' are accounts and groups\.", "reviewers.source"),
            (@"reviewers belong to a step that determines an approver\.", "reviewers.needless"),
            (@"a quorum needs at least one approver\.", "quorum"),
            (@"(\d+) approvals cannot be reached by (\d+) accounts\.", "quorum.unreachable"),
            (@"the condition is not valid WQL: (.*)", "condition"),
            (@"a step needs at least an hour\.", "hours"),

            // the step editor
            (@"The steps of the policy cannot be read\.", "unreadable"),
            (@"approvers belong into a step\.", "approver.outside"),
            (@"the step needs a name\.", "step.name"),
            (@"the name takes no colon and does not start with '#'\.", "step.name.invalid"),
            (@"a step holds approvers only\.", "step.content"),
            (@"choose who approves\.", "approver.empty"),
            (@"choose whether any, all or a number of approvers decide\.", "mode"),
            (@"say how many have to approve\.", "quorum"),
            (@"the step cannot be written; check its approvers and its condition\.", "step.unwritable"),

            // the policy
            (@"A decisive field does not belong to the class\.", "policy.fields"),
            (@"The policy is missing\.", "policy.missing"),
            (@"The request body must describe an approval policy\.", "policy.missing"),
            (@"The policy needs a name\.", "policy.name"),
            (@"The workspace already has a policy named '(.*)'\.", "policy.name.taken"),
            (@"The policy needs a class of its workspace\.", "policy.class"),
            (@"Unknown access modifier '(.*)'\.", "policy.modifier"),
            (@"The (request|approved|rejected) state does not belong to the class's workflow\.", "policy.status"),
            (@"The request state cannot be the state an approval ends in\.", "policy.status.loop"),

            // the approval
            (@"The approval policy is not in use\.", "request.disabled"),
            (@"The policy does not approve objects of this class\.", "request.class"),
            (@"An approval under this policy is already pending\.", "request.pending"),
            (@"Choose to approve or to reject\.", "decide.verdict"),
            (@"A rejection needs a reason\.", "decide.reason"),
            (@"The approval does not exist\.", "decide.missing"),
            (@"The approval has already been decided\.", "decide.done"),
            (@"You do not decide this step of the approval\.", "decide.forbidden"),
            (@"The approval is being decided by somebody else; try again\.", "decide.busy"),
            (@"Only the requester or an administrator withdraws an approval\.", "cancel.forbidden"),

            // an approval that counts no longer
            (@"Requested again: (.*) changed\.", "repeated"),
            (@"Withdrawn: (.*) changed after the request\.", "superseded"),
            (@"Withdrawn: the object was moved to '(.*)'\.", "moved"),

            // the move of the object after the decision
            (@"The move after the decision was refused: \w* ?(.*)", "outcome.refused"),
            (@"The move after the decision failed: (.*)", "outcome.failed"),
            (@"The class has no workflow field\.", "outcome.workflow"),
            (@"The workflow has no state '(.*)'\.", "outcome.status")
        }
        .Select(x => (new Regex($"^{x.Pattern}$", RegexOptions.CultureInvariant | RegexOptions.Singleline), Prefix + x.Key))
        .ToArray();

        // the query parser names its problem by a key of its own
        private static readonly Regex Key = new(@"^[a-z]+(\.[a-z]+)+:[a-z_.]+$", RegexOptions.CultureInvariant);
        private static readonly Regex Line = new(@"^Line (\d+):\s*(.*)$", RegexOptions.CultureInvariant | RegexOptions.Singleline);
        private static readonly Regex Step = new(@"^(\d+(?: [^:]*)?):\s+(.*)$", RegexOptions.CultureInvariant | RegexOptions.Singleline);

        /// <summary>
        /// Gets the i18n keys of the sentences.
        /// </summary>
        public static IEnumerable<string> Keys => Sentences.Select(x => x.Key).Append(Prefix + "line").Append(Prefix + "step").Distinct();

        /// <summary>
        /// Tells a problem.
        /// </summary>
        /// <param name="problem">The problem as it was checked.</param>
        /// <param name="translate">Translates a key for the reader.</param>
        /// <returns>The sentence in the reader's language.</returns>
        public static string Translate(string problem, Func<string, string> translate)
        {
            if (string.IsNullOrWhiteSpace(problem))
            {
                return problem;
            }

            if (Line.Match(problem) is { Success: true } line)
            {
                return string.Format(translate(Prefix + "line"), line.Groups[1].Value, Sentence(line.Groups[2].Value, translate));
            }

            return Step.Match(problem) is { Success: true } step
                ? string.Format(translate(Prefix + "step"), step.Groups[1].Value, Sentence(step.Groups[2].Value, translate))
                : Sentence(problem, translate);
        }

        /// <summary>
        /// Tells one sentence without its line or step.
        /// </summary>
        /// <param name="sentence">The sentence as it was checked.</param>
        /// <param name="translate">Translates a key for the reader.</param>
        /// <returns>The sentence in the reader's language, or as it is when it is unknown.</returns>
        private static string Sentence(string sentence, Func<string, string> translate)
        {
            foreach (var (pattern, key) in Sentences)
            {
                if (pattern.Match(sentence) is { Success: true } match)
                {
                    return string.Format(translate(key), [.. match.Groups.Values.Skip(1).Select(x => (object)(Key.IsMatch(x.Value) ? translate(x.Value) : x.Value))]);
                }
            }

            return sentence;
        }
    }
}
