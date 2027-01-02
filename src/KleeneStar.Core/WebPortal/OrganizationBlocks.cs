using KleeneStar.Core.WebApproval;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using WebExpress.WebIndex.Queries;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WebPortal
{
    /// <summary>
    /// The responsibilities of an organization beside its head, as the tree of a block editor: a
    /// function with the groups and accounts that carry it in a lane beneath.
    /// </summary>
    internal static class OrganizationBlocks
    {
        private const string Function = "function";
        private const string Holders = "holders";
        private const string Prefix = "kleenestar.core:organization.responsibility";

        /// <summary>
        /// The longest name of a function.
        /// </summary>
        private const int MaxLength = 64;

        /// <summary>
        /// Creates the editor.
        /// </summary>
        /// <param name="item">The organization, or <see langword="null"/> for a new one.</param>
        /// <returns>The editor, named <c>responsibilities</c>.</returns>
        public static ControlFormItemInputBlocks Create(Organization item)
        {
            var input = new ControlFormItemInputBlocks("organization-responsibilities")
            {
                Classes = ["wx-avatar-selection"],
                Name = _ => "responsibilities",
                Label = _ => $"{Prefix}.label",
                Help = _ => $"{Prefix}.help",
                Placeholder = _ => $"{Prefix}.empty"
            };
            var function = new ControlFormItemInputBlockType(Function, $"{Prefix}.function.label")
            {
                Description = $"{Prefix}.function.description",
                Icon = new IconSitemap(),
                Summary = "{name}"
            };
            var holders = new ControlFormItemInputBlockBranch(Holders, $"{Prefix}.holders");

            holders.Accepts.AddRange([ApprovalBlocks.GroupApprover, ApprovalBlocks.AccountApprover]);
            function.Fields.Add(new ControlFormItemInputBlockField("name", $"{Prefix}.function.name") { Required = true, Placeholder = $"{Prefix}.function.placeholder" });
            function.Branches.Add(holders);

            var chosen = (item?.Responsibilities ?? []).SelectMany(x => x.IdentityIds).ToHashSet();
            var group = ApprovalBlocks.GroupType(x => x.Id.ToString());
            var account = ApprovalBlocks.AccountType(x => x.Id.ToString(), chosen);

            group.Description = $"{Prefix}.group.description";
            account.Description = $"{Prefix}.account.description";
            group.Category = account.Category = $"{Prefix}.holders";

            input.Add(function, group, account);
            input.Accepts.Add(Function);

            return input;
        }

        /// <summary>
        /// Returns the responsibilities beside the head as the tree of the editor.
        /// </summary>
        /// <param name="item">The organization.</param>
        /// <returns>The tree as JSON, empty when there are none.</returns>
        public static string ToTree(Organization item)
        {
            var identities = CoreHub.IdentityManager.GetIdentities(new Query<Identity>()).Select(x => x.Id).ToHashSet();
            var groups = CoreHub.GroupManager.GetGroups(new Query<Group>()).Select(x => x.Id).ToHashSet();
            var tree = new JsonArray([.. item.Responsibilities
                .Where(x => !IsHead(x.Function))
                .Select(x => Block(Function, x.Function, new JsonArray(new JsonObject
                {
                    ["key"] = Holders,
                    ["fields"] = new JsonObject(),

                    // who was removed meanwhile carries nothing anymore
                    ["blocks"] = new JsonArray(
                    [
                        .. x.GroupIds.Where(groups.Contains).Select(id => Block(ApprovalBlocks.GroupApprover, id.ToString(), [])),
                        .. x.IdentityIds.Where(identities.Contains).Select(id => Block(ApprovalBlocks.AccountApprover, id.ToString(), []))
                    ])
                })))]);

            return tree.Count == 0 ? string.Empty : tree.ToJsonString();
        }

        /// <summary>
        /// Reads the responsibilities beside the head from the tree of the editor.
        /// </summary>
        /// <param name="tree">The tree as JSON.</param>
        /// <param name="translate">Translates a key for the reader.</param>
        /// <param name="problem">What keeps them from being saved, or <see langword="null"/>.</param>
        /// <returns>The responsibilities.</returns>
        public static List<OrganizationResponsibility> Read(string tree, Func<string, string> translate, out string problem)
        {
            var found = new List<OrganizationResponsibility>();
            JsonArray blocks;

            problem = null;

            try
            {
                blocks = string.IsNullOrWhiteSpace(tree) ? [] : JsonNode.Parse(tree) as JsonArray;
            }
            catch (JsonException)
            {
                blocks = null;
            }

            if (blocks is null || blocks.Any(x => x is not JsonObject block || block["type"]?.ToString() != Function))
            {
                problem = translate($"{Prefix}.unreadable");

                return found;
            }

            foreach (var block in blocks.OfType<JsonObject>())
            {
                var name = Field(block);
                var named = (block["branches"] as JsonArray ?? [])
                    .OfType<JsonObject>()
                    .SelectMany(x => (x["blocks"] as JsonArray ?? []).OfType<JsonObject>())
                    .Select(x => Guid.TryParse(Field(x), out var id) ? id : Guid.Empty)
                    .ToList();

                if (!IsWritable(name) || IsHead(name) || string.Equals(name, translate("kleenestar.core:organization.head"), StringComparison.OrdinalIgnoreCase))
                {
                    problem = string.Format(translate($"{Prefix}.function.invalid"), name, MaxLength);
                }
                else if (found.Any(x => string.Equals(x.Function, name, StringComparison.OrdinalIgnoreCase)))
                {
                    problem = string.Format(translate($"{Prefix}.function.taken"), name);
                }
                else
                {
                    var responsibility = Carried(name, named);

                    if (responsibility is null)
                    {
                        problem = string.Format(translate($"{Prefix}.holders.missing"), name);
                    }
                    else
                    {
                        found.Add(responsibility);
                    }
                }

                if (problem is not null)
                {
                    return found;
                }
            }

            return found;
        }

        /// <summary>
        /// Returns who carries a function.
        /// </summary>
        /// <param name="function">The function.</param>
        /// <param name="ids">The ids of accounts and groups.</param>
        /// <returns>The responsibility, or <see langword="null"/> when none of them exists. The
        /// built-in groups are left out: everybody would be responsible.</returns>
        public static OrganizationResponsibility Carried(string function, IReadOnlyCollection<Guid> ids)
        {
            var responsibility = new OrganizationResponsibility
            {
                Function = function,
                IdentityIds = [.. CoreHub.IdentityManager.GetIdentities(new Query<Identity>()).Select(x => x.Id).Where(ids.Contains)],
                GroupIds = [.. CoreHub.GroupManager.GetGroups(new Query<Group>()).Select(x => x.Id).Where(x => x != Group.AuthenticatedId && x != Group.AnonymousId && ids.Contains(x))]
            };

            return responsibility.IdentityIds.Count + responsibility.GroupIds.Count == 0 ? null : responsibility;
        }

        /// <summary>
        /// Determines whether a function is the head of the organization.
        /// </summary>
        /// <param name="function">The function.</param>
        /// <returns><see langword="true"/> for the head.</returns>
        public static bool IsHead(string function)
        {
            return string.Equals(function, OrganizationResponsibility.Head, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Determines whether the step of an approval policy can name a function: a name holding
        /// a comma or words such as <c>if</c> would be read as something else.
        /// </summary>
        /// <param name="function">The function.</param>
        /// <returns><see langword="true"/> when it can.</returns>
        private static bool IsWritable(string function)
        {
            if (function.Length is 0 or > MaxLength)
            {
                return false;
            }

            var written = new ApproverReference(ResponsibleApproverSource.SourceKey, function, null);
            var line = ApprovalSteps.Parse($"x: any {written} else y").SingleOrDefault();

            return line is { Condition: null, DueHours: null }
                && line.Approvers.SequenceEqual([written.ToString()])
                && line.Reviewers.SequenceEqual(["y"])
                && ApproverReference.Parse(line.Approvers[0]) == written
                && !function.Contains(':');
        }

        /// <summary>
        /// Returns a block.
        /// </summary>
        /// <param name="type">The key of its type.</param>
        /// <param name="name">What it names.</param>
        /// <param name="branches">Its branches.</param>
        /// <returns>The block.</returns>
        private static JsonObject Block(string type, string name, JsonArray branches)
        {
            return new JsonObject { ["type"] = type, ["fields"] = new JsonObject { ["name"] = name }, ["branches"] = branches };
        }

        /// <summary>
        /// Returns what a block names, as one trimmed line.
        /// </summary>
        /// <param name="block">The block.</param>
        /// <returns>The name, empty when it is missing.</returns>
        private static string Field(JsonObject block)
        {
            return string.Join(' ', ((block["fields"] as JsonObject)?["name"]?.ToString() ?? string.Empty).Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
        }
    }
}
