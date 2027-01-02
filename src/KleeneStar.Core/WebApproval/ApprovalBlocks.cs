using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebQuickfilter;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using WebExpress.WebIndex.Queries;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;
using Group = KleeneStar.Model.Entities.Group;

namespace KleeneStar.Core.WebApproval
{
    /// <summary>
    /// Converts the steps of an approval policy between their text and the tree of the graphical
    /// step editor.
    /// </summary>
    /// <remarks>
    /// The text of a policy stays canonical (<see cref="ApprovalSteps"/>); the editor shows a
    /// step as a card with its approvers - groups, accounts and somebody determined when the
    /// approval is requested - in a lane beneath it, and a second lane for the reviewers who
    /// decide when nobody could be determined. What the
    /// tree cannot hold, a comment or a line that does not read, stays a block of text, so
    /// opening and saving a policy never drops a line.
    /// </remarks>
    public static class ApprovalBlocks
    {
        /// <summary>
        /// The block of a step.
        /// </summary>
        public const string Step = "step";

        /// <summary>
        /// The block of a group that approves.
        /// </summary>
        public const string GroupApprover = "group";

        /// <summary>
        /// The block of an account that approves.
        /// </summary>
        public const string AccountApprover = "account";

        /// <summary>
        /// The block of an approver determined when the approval is requested.
        /// </summary>
        public const string SourceApprover = "source";

        /// <summary>
        /// The block of the lines the editor cannot show as a step.
        /// </summary>
        public const string Text = "text";

        /// <summary>
        /// The branch of a step that holds its approvers.
        /// </summary>
        public const string Approvers = "approvers";

        /// <summary>
        /// The branch of a step that holds who decides when an approver cannot be determined.
        /// </summary>
        public const string Reviewers = "reviewers";

        /// <summary>
        /// What the field <em>whose unit</em> of a determined approver says when it is the
        /// applicant's. No field can be called that.
        /// </summary>
        public const string Applicant = "*";

        private const string Unit = "unit";
        private const string GroupPrefix = "group:";
        private const string Prefix = "kleenestar.core:approval.editor";

        /// <summary>
        /// Adds the block types of a policy to an editor and limits where they stand: steps at the
        /// top, approvers within a step.
        /// </summary>
        /// <param name="input">The editor.</param>
        /// <param name="fields">The fields of the classes a policy may approve; those a source
        /// accepts are offered to be asked instead of the applicant.</param>
        /// <returns>The editor.</returns>
        public static ControlFormItemInputBlocks Configure(ControlFormItemInputBlocks input, IEnumerable<Field> fields = null)
        {
            var step = new ControlFormItemInputBlockType(Step, $"{Prefix}.step.label")
            {
                Description = $"{Prefix}.step.description",
                Category = $"{Prefix}.category.steps",
                Icon = new IconStamp(),
                Summary = "{name} · {mode}"
            };
            var mode = new ControlFormItemInputBlockField("mode", $"{Prefix}.step.mode", TypeBlockField.Select) { Required = true, Default = "any" };

            mode.Options.Add(new ControlFormItemInputBlockOption("any", "kleenestar.core:approval.mode.any"));
            mode.Options.Add(new ControlFormItemInputBlockOption("all", "kleenestar.core:approval.mode.all"));
            mode.Options.Add(new ControlFormItemInputBlockOption("quorum", "kleenestar.core:approval.mode.quorum"));

            step.Fields.Add(new ControlFormItemInputBlockField("name", $"{Prefix}.step.name") { Required = true, Placeholder = $"{Prefix}.step.name.placeholder" });
            step.Fields.Add(mode);
            step.Fields.Add(new ControlFormItemInputBlockField("quorum", $"{Prefix}.step.quorum", TypeBlockField.Number) { Default = "2", Help = $"{Prefix}.step.quorum.help" });
            step.Fields.Add(new ControlFormItemInputBlockField("hours", $"{Prefix}.step.hours", TypeBlockField.Number) { Help = $"{Prefix}.step.hours.help" });
            step.Fields.Add(new ControlFormItemInputBlockField("condition", $"{Prefix}.step.condition") { Placeholder = $"{Prefix}.step.condition.placeholder", Help = $"{Prefix}.step.condition.help" });

            var approvers = new ControlFormItemInputBlockBranch(Approvers, $"{Prefix}.step.approvers");

            approvers.Accepts.AddRange([SourceApprover, GroupApprover, AccountApprover]);
            step.Branches.Add(approvers);

            var reviewers = new ControlFormItemInputBlockBranch(Reviewers, $"{Prefix}.step.reviewers");

            reviewers.Accepts.AddRange([GroupApprover, AccountApprover]);
            step.Branches.Add(reviewers);

            var source = new ControlFormItemInputBlockType(SourceApprover, $"{Prefix}.source.label")
            {
                Description = $"{Prefix}.source.description",
                Category = $"{Prefix}.category.approvers",
                Icon = new IconSitemap(),
                Summary = "{name} ({unit})"
            };
            var sources = new ControlFormItemInputBlockField("name", $"{Prefix}.source.label", TypeBlockField.Select)
            {
                Required = true,
                Placeholder = $"{Prefix}.source.placeholder",
                Help = $"{Prefix}.source.help"
            };

            foreach (var item in CoreHub.ApproverSourceManager.Sources)
            {
                // one that has to be told what is meant is offered once for each answer
                sources.Options.AddRange((item.Arguments?.Select(x => (new ApproverReference(item.Key, x, null).Choice, x)) ?? [(item.Key, item.Label)])
                    .Select(x => new ControlFormItemInputBlockOption(x.Item1, x.Item2) { Icon = item.Icon ?? new IconSitemap() }));
            }

            source.Fields.Add(sources);

            var unit = new ControlFormItemInputBlockField(Unit, $"{Prefix}.source.unit", TypeBlockField.Select) { Required = true, Default = Applicant, Help = $"{Prefix}.source.unit.help" };

            unit.Options.Add(new ControlFormItemInputBlockOption(Applicant, $"{Prefix}.source.unit.applicant") { Icon = new IconUser() });
            unit.Options.AddRange((fields ?? [])
                .Where(x => CoreHub.ApproverSourceManager.Sources.Any(y => y.AcceptsField(x)))
                .Select(x => (Name: ObjectFieldAttributes.NameOf(x.Name), Field: x))
                .Where(x => x.Name is not null)
                .DistinctBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x.Field.DisplayName ?? x.Field.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(x => new ControlFormItemInputBlockOption(x.Name, x.Field.DisplayName ?? x.Field.Name) { Icon = ChoiceIcon.Type(x.Field.FieldType) }));
            source.Fields.Add(unit);

            var text = new ControlFormItemInputBlockType(Text, $"{Prefix}.text.label")
            {
                Description = $"{Prefix}.text.description",
                Category = $"{Prefix}.category.steps",
                Icon = new IconCode(),
                Summary = "{lines}",
                Hidden = true
            };

            text.Fields.Add(new ControlFormItemInputBlockField("lines", $"{Prefix}.text.lines", TypeBlockField.Multiline) { Help = $"{Prefix}.text.lines.help" });

            input.Add(step, source, GroupType(x => x.Name), AccountType(x => x.UserName), text);

            // the palette never offers a text, but one that was read has to keep its place
            input.Accepts.AddRange([Step, Text]);

            return input;
        }

        /// <summary>
        /// Returns the block of a group, offering every group that can decide.
        /// </summary>
        /// <param name="value">What the block carries of a group: its name, or its id.</param>
        /// <returns>The block type.</returns>
        internal static ControlFormItemInputBlockType GroupType(Func<Group, string> value)
        {
            var group = new ControlFormItemInputBlockType(GroupApprover, $"{Prefix}.group.label")
            {
                Description = $"{Prefix}.group.description",
                Category = $"{Prefix}.category.approvers",
                Icon = new IconUsers(),
                Summary = "{name}"
            };
            var groups = new ControlFormItemInputBlockField("name", $"{Prefix}.group.label", TypeBlockField.Select) { Required = true, Placeholder = $"{Prefix}.group.placeholder" };

            // a group has no picture of its own, so all of them carry the symbol of a group
            var groupIcon = new IconUsers();

            // the built-in groups have no members on record, so nobody could decide for them
            foreach (var item in CoreHub.GroupManager.GetGroups(new Query<Group>())
                .Where(x => x.Id != Group.AuthenticatedId && x.Id != Group.AnonymousId && !string.IsNullOrWhiteSpace(x.Name))
                .OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase))
            {
                groups.Options.Add(new ControlFormItemInputBlockOption(value(item), item.Name) { Icon = groupIcon });
            }

            group.Fields.Add(groups);

            return group;
        }

        /// <summary>
        /// Returns the block of an account, offering every active one.
        /// </summary>
        /// <param name="value">What the block carries of an account: its user name, or its id.</param>
        /// <param name="chosen">The accounts offered although they are not active, because they
        /// are already named.</param>
        /// <returns>The block type.</returns>
        internal static ControlFormItemInputBlockType AccountType(Func<Identity, string> value, IReadOnlyCollection<Guid> chosen = null)
        {
            var account = new ControlFormItemInputBlockType(AccountApprover, $"{Prefix}.account.label")
            {
                Description = $"{Prefix}.account.description",
                Category = $"{Prefix}.category.approvers",
                Icon = new IconUser(),
                Summary = "{name}"
            };
            var accounts = new ControlFormItemInputBlockField("name", $"{Prefix}.account.label", TypeBlockField.Select) { Required = true, Placeholder = $"{Prefix}.account.placeholder" };

            foreach (var identity in CoreHub.IdentityManager.GetIdentities(new Query<Identity>())
                .Where(x => (x.State == IdentityState.Active || chosen?.Contains(x.Id) == true) && !string.IsNullOrWhiteSpace(x.UserName))
                .OrderBy(x => x.Name ?? x.UserName, StringComparer.CurrentCultureIgnoreCase))
            {
                var named = !string.IsNullOrWhiteSpace(identity.Name);

                accounts.Options.Add(new ControlFormItemInputBlockOption(value(identity), named ? $"{identity.Name} ({identity.UserName})" : identity.UserName)
                {
                    Icon = InitialsAvatar.ResolveIcon(identity.Avatar, identity.Id, named ? identity.Name : identity.UserName)
                });
            }

            account.Fields.Add(accounts);

            return account;
        }

        /// <summary>
        /// Reads the steps of a policy as the tree of the editor.
        /// </summary>
        /// <param name="script">The steps, one per line.</param>
        /// <returns>The tree as JSON.</returns>
        public static string ToTree(string script)
        {
            var tree = new JsonArray();
            var kept = new List<string>();

            void Flush()
            {
                if (kept.Count > 0)
                {
                    tree.Add(Block(Text, new JsonObject { ["lines"] = string.Join("\n", kept) }));
                    kept.Clear();
                }
            }

            foreach (var line in (script ?? string.Empty).Replace("\r\n", "\n").Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0))
            {
                if (ApprovalSteps.Parse(line).SingleOrDefault() is not { } step)
                {
                    kept.Add(line);
                    continue;
                }

                Flush();

                var block = Block(Step, new JsonObject
                {
                    ["name"] = step.Name,
                    ["mode"] = step.Mode.ToString().ToLowerInvariant(),
                    ["quorum"] = step.Mode == ApprovalMode.Quorum ? step.Quorum.ToString(CultureInfo.InvariantCulture) : "2",
                    ["hours"] = step.DueHours?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                    ["condition"] = step.Condition ?? string.Empty
                });

                block["branches"] = new JsonArray(Branch(Approvers, step.Approvers), Branch(Reviewers, step.Reviewers));
                tree.Add(block);
            }

            Flush();

            return tree.ToJsonString();

            static JsonObject Branch(string key, IEnumerable<string> people) => new()
            {
                ["key"] = key,
                ["fields"] = new JsonObject(),
                ["blocks"] = new JsonArray([.. people.Select(Approver)])
            };
        }

        /// <summary>
        /// Writes the tree of the editor as the steps of a policy.
        /// </summary>
        /// <param name="tree">The tree as JSON.</param>
        /// <returns>The steps, and what keeps the tree from being written.</returns>
        public static ApprovalBlockSteps ToSteps(string tree)
        {
            var lines = new List<string>();
            var labels = new Dictionary<int, string>();
            var problems = new List<string>();
            JsonArray blocks;

            try
            {
                blocks = string.IsNullOrWhiteSpace(tree) ? [] : JsonNode.Parse(tree) as JsonArray;
            }
            catch (JsonException)
            {
                blocks = null;
            }

            if (blocks is null)
            {
                return new ApprovalBlockSteps(string.Empty, labels, ["The steps of the policy cannot be read."]);
            }

            var number = 0;

            foreach (var block in blocks.OfType<JsonObject>())
            {
                number++;

                var fields = block["fields"] as JsonObject ?? [];
                var type = block["type"]?.ToString();
                var name = Field(fields, "name");
                var label = name.Length > 0 && !name.Contains(':') ? $"{number} {name}" : $"{number}";

                switch (type)
                {
                    case Text:
                        foreach (var line in (fields["lines"]?.ToString() ?? string.Empty).Replace("\r\n", "\n").Split('\n').Where(x => x.Trim().Length > 0))
                        {
                            lines.Add(line.Trim());
                            labels[lines.Count] = $"{number}";
                        }

                        break;

                    case Step:
                        var found = problems.Count;
                        var written = WriteStep(block, fields, name, label, problems);

                        if (problems.Count == found)
                        {
                            lines.Add(written);
                            labels[lines.Count] = label;
                        }

                        break;

                    default:
                        problems.Add($"{number}: approvers belong into a step.");
                        break;
                }
            }

            return new ApprovalBlockSteps(string.Join("\n", lines), labels, problems);
        }

        /// <summary>
        /// Writes one step as its line.
        /// </summary>
        /// <param name="block">The block of the step with its approvers.</param>
        /// <param name="fields">The fields of the block.</param>
        /// <param name="name">The name of the step.</param>
        /// <param name="label">The number and name the problems of the step are told with.</param>
        /// <param name="problems">Receives what keeps the step from being written.</param>
        /// <returns>The line; it is of use only when no problem was added.</returns>
        private static string WriteStep(JsonObject block, JsonObject fields, string name, string label, List<string> problems)
        {
            var mode = Field(fields, "mode").ToLowerInvariant();
            var hours = Field(fields, "hours");
            var condition = Field(fields, "condition");
            var approvers = new List<string>();
            var reviewers = new List<string>();

            if (name.Length == 0)
            {
                problems.Add($"{label}: the step needs a name.");
            }
            else if (name.Contains(':') || name.StartsWith('#'))
            {
                problems.Add($"{label}: the name takes no colon and does not start with '#'.");
            }

            foreach (var (branch, approver) in (block["branches"] as JsonArray ?? [])
                .OfType<JsonObject>()
                .SelectMany(x => (x["blocks"] as JsonArray ?? []).OfType<JsonObject>(), (x, y) => (x["key"]?.ToString(), y)))
            {
                var type = approver["type"]?.ToString();
                var entered = approver["fields"] as JsonObject ?? [];
                var value = Field(entered, "name");
                var unit = Field(entered, Unit);

                if (branch == Reviewers && type == SourceApprover)
                {
                    problems.Add($"{label}: the reviewers after 'else' are accounts and groups.");
                }
                else if (type is not (GroupApprover or AccountApprover or SourceApprover))
                {
                    problems.Add($"{label}: a step holds approvers only.");
                }
                else if (value.Length == 0)
                {
                    problems.Add($"{label}: choose who approves.");
                }
                else
                {
                    (branch == Reviewers ? reviewers : approvers).Add(type switch
                    {
                        GroupApprover => GroupPrefix + value,
                        SourceApprover => ApprovalSteps.SourcePrefix + value + (unit.Length == 0 || unit == Applicant ? string.Empty : ApprovalSteps.SourcePrefix + unit),
                        _ => value
                    });
                }
            }

            approvers = [.. approvers.Distinct(StringComparer.OrdinalIgnoreCase)];
            reviewers = [.. reviewers.Distinct(StringComparer.OrdinalIgnoreCase)];

            var determined = approvers.Any(ApprovalSteps.IsSource);

            // an approval nobody can decide would wait forever
            if (determined && reviewers.Count == 0)
            {
                problems.Add($"{label}: name after 'else' who decides when nobody can be determined.");
            }
            else if (!determined && reviewers.Count > 0)
            {
                problems.Add($"{label}: reviewers belong to a step that determines an approver.");
            }

            if (approvers.Count == 0 && !problems.Any(x => x.StartsWith($"{label}: choose", StringComparison.Ordinal)))
            {
                problems.Add($"{label}: name the approvers.");
            }

            // never guessed: another mode than the one meant could ask for fewer approvals
            if (mode is not ("any" or "all" or "quorum"))
            {
                problems.Add($"{label}: choose whether any, all or a number of approvers decide.");
            }

            var quorum = 0;

            if (mode == "quorum" && (!int.TryParse(Field(fields, "quorum"), NumberStyles.None, CultureInfo.InvariantCulture, out quorum) || quorum < 1))
            {
                problems.Add($"{label}: say how many have to approve.");
            }

            var due = 0;

            if (hours.Length > 0 && (!int.TryParse(hours, NumberStyles.None, CultureInfo.InvariantCulture, out due) || due < 1))
            {
                problems.Add($"{label}: a step needs at least an hour.");
            }

            var how = mode == "quorum" ? $"{quorum} of" : mode;
            var line = $"{name}: {how} {string.Join(", ", approvers)}"
                + (reviewers.Count > 0 ? $" else {string.Join(", ", reviewers)}" : string.Empty)
                + (condition.Length > 0 ? $" if {condition}" : string.Empty)
                + (due > 0 ? $" within {due}h" : string.Empty);

            // what is written has to read as what was entered: a name such as "what if" would not
            if (!problems.Any(x => x.StartsWith($"{label}:", StringComparison.Ordinal))
                && (ApprovalSteps.Parse(line).SingleOrDefault() is not { } read
                    || read.Name != name
                    || !read.Approvers.SequenceEqual(approvers)
                    || !read.Reviewers.SequenceEqual(reviewers)
                    || (read.Condition ?? string.Empty) != condition
                    || (read.DueHours ?? 0) != due))
            {
                problems.Add($"{label}: the step cannot be written; check its approvers and its condition.");
            }

            return line;
        }

        /// <summary>
        /// Returns the block of an approver as written in a policy. An account named by its
        /// address or display name becomes its user name, which is what the editor offers.
        /// </summary>
        /// <param name="text">The approver: an account, <c>group:</c> with the name of a group, or
        /// <c>@</c> with a source (<see cref="ApproverReference"/>).</param>
        /// <returns>The block.</returns>
        private static JsonNode Approver(string text)
        {
            if (ApprovalSteps.IsSource(text))
            {
                var reference = ApproverReference.Parse(text);

                // spelled as the editor offers it, whatever the case it was written in
                if (CoreHub.ApproverSourceManager.Get(reference.Key) is { } source)
                {
                    reference = reference with
                    {
                        Key = source.Key,
                        Argument = source.Arguments?.FirstOrDefault(x => string.Equals(x, reference.Argument, StringComparison.OrdinalIgnoreCase)) ?? reference.Argument
                    };
                }

                return Block(SourceApprover, new JsonObject
                {
                    ["name"] = reference.Choice,
                    [Unit] = reference.Field is null ? Applicant : ObjectFieldAttributes.NameOf(reference.Field) ?? reference.Field
                });
            }

            return text.StartsWith(GroupPrefix, StringComparison.OrdinalIgnoreCase)
                ? Block(GroupApprover, new JsonObject { ["name"] = (ApprovalSteps.ResolveApprover(text) as Group)?.Name ?? text[GroupPrefix.Length..].Trim() })
                : Block(AccountApprover, new JsonObject { ["name"] = ApprovalSteps.ResolveApprover(text) is Identity { UserName.Length: > 0 } identity ? identity.UserName : text });
        }

        /// <summary>
        /// Returns a block without branches.
        /// </summary>
        /// <param name="type">The key of its type.</param>
        /// <param name="fields">Its fields.</param>
        /// <returns>The block.</returns>
        private static JsonObject Block(string type, JsonObject fields)
        {
            return new JsonObject { ["type"] = type, ["fields"] = fields, ["branches"] = new JsonArray() };
        }

        /// <summary>
        /// Returns a field as one trimmed line.
        /// </summary>
        /// <param name="fields">The fields of a block.</param>
        /// <param name="name">The name of the field.</param>
        /// <returns>The value, empty when the field is missing.</returns>
        private static string Field(JsonObject fields, string name)
        {
            return string.Join(' ', (fields[name]?.ToString() ?? string.Empty).Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        }
    }

    /// <summary>
    /// The steps the editor's tree was written as.
    /// </summary>
    /// <param name="Text">The steps, one per line.</param>
    /// <param name="Labels">The number and name of the step each line came from.</param>
    /// <param name="Problems">What kept the tree from being written.</param>
    public sealed record ApprovalBlockSteps(string Text, IReadOnlyDictionary<int, string> Labels, IReadOnlyList<string> Problems)
    {
        private static readonly Regex LinePrefix = new(@"^Line (\d+):\s*", RegexOptions.CultureInvariant);

        /// <summary>
        /// Names the step a problem of the text is about, instead of a line nobody saw.
        /// </summary>
        /// <param name="problems">The problems of the text.</param>
        /// <returns>The problems, each naming its step.</returns>
        public IEnumerable<string> Explain(IEnumerable<string> problems)
        {
            return problems.Select(problem => LinePrefix.Match(problem) is { Success: true } match
                && int.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var line)
                && Labels.TryGetValue(line, out var label)
                    ? $"{label}: {problem[match.Length..]}"
                    : problem);
        }
    }
}
