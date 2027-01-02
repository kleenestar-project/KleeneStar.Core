using KleeneStar.Core.WebApproval;
using KleeneStar.Core.WebManager;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebIndex.Queries;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebIdentity
{
    /// <summary>
    /// Who carries a function for somebody, or why nobody could be determined.
    /// </summary>
    /// <param name="Identities">The accounts.</param>
    /// <param name="Groups">The groups whose members carry it.</param>
    /// <param name="Problem">The internationalization key of the reason, or <see langword="null"/>.</param>
    public sealed record ResponsibilityLookup(IReadOnlyList<Guid> Identities, IReadOnlyList<Guid> Groups, string Problem);

    /// <summary>
    /// The responsibilities of the organizations as they are now: who leads the unit somebody
    /// belongs to, or carries another function in it (<see cref="Organization.Responsibilities"/>).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Nobody is assigned a manager. A unit names who is responsible, and that holds for all its
    /// members and for the units beneath it that name nobody themselves. The search starts at the
    /// lowest units and climbs: a unit that names nobody, nobody active, or only somebody who may
    /// not decide about the matter passes the question on to the one above it. The head of a unit
    /// is thereby answered with the head of the next higher one.
    /// </para>
    /// <para>
    /// Only administrators maintain organizations, and the department of a profile is never
    /// asked: everybody writes their own and would choose who approves for them. Nothing is
    /// guessed either. Units that lead to different people end without an answer and with the
    /// reason, so the caller can ask a person instead.
    /// </para>
    /// </remarks>
    public sealed class Responsibility
    {
        private const string Prefix = "kleenestar.core:responsibility.problem.";

        private readonly IReadOnlyList<Organization> _organizations;
        private readonly Dictionary<Guid, Organization> _units;
        private readonly Dictionary<Guid, Identity> _identities;
        private readonly Dictionary<Guid, List<Guid>> _members;

        /// <summary>
        /// Reads the organizations, the accounts and their groups.
        /// </summary>
        private Responsibility()
        {
            _organizations = CoreHub.OrganizationManager.GetOrganizations();
            _units = _organizations.ToDictionary(x => x.Id);
            _identities = CoreHub.IdentityManager.GetIdentities(new Query<Identity>()).ToDictionary(x => x.Id);
            _members = _identities.Values
                .Where(x => x.State == IdentityState.Active)
                .SelectMany(x => OrganizationManager.ActiveGroupsOf(x), (x, group) => (Group: group, x.Id))
                .GroupBy(x => x.Group)
                .ToDictionary(x => x.Key, x => x.Select(y => y.Id).ToList());
        }

        /// <summary>
        /// Reads the responsibilities as they are now.
        /// </summary>
        /// <returns>The responsibilities.</returns>
        public static Responsibility Load()
        {
            return new Responsibility();
        }

        /// <summary>
        /// Returns the functions the administrators named beside <see cref="OrganizationResponsibility.Head"/>.
        /// </summary>
        /// <returns>The names, each once.</returns>
        public static IReadOnlyList<string> Functions()
        {
            return [.. CoreHub.OrganizationManager.GetOrganizations()
                .SelectMany(x => x.Responsibilities)
                .Select(x => x.Function)
                .Where(x => !string.IsNullOrWhiteSpace(x) && !IsHead(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase)];
        }

        /// <summary>
        /// Determines whether a field of an object can name the unit whose responsibility is
        /// asked: a text by the name or a code of the organization, a reference by the key or the
        /// summary of the object it leads to, an account by the units it belongs to.
        /// </summary>
        /// <param name="field">The field.</param>
        /// <returns><see langword="true"/> when it can.</returns>
        public static bool NamesUnit(Field field)
        {
            return field?.FieldType is FieldType.Text or FieldType.Number or FieldType.Selection or FieldType.Radio
                or FieldType.Choice or FieldType.Tag or FieldType.Reference or FieldType.User;
        }

        /// <summary>
        /// Answers an approval: who carries a function in the unit the asked field names, else in
        /// the one the applicant belongs to.
        /// </summary>
        /// <param name="context">What is to be approved, and for whom.</param>
        /// <param name="function">The function.</param>
        /// <returns>The accounts and groups, or why there are none.</returns>
        public static ApproverResolution Approvers(ApproverContext context, string function)
        {
            var found = context.Field is null
                ? Load().Of(context.ApplicantId, function, context.Excluded)
                : Load().Of(context.Object, context.Field, function, context.Excluded);

            return found.Problem is null ? ApproverResolution.Of(found.Identities, found.Groups) : ApproverResolution.Undetermined(found.Problem);
        }

        /// <summary>
        /// Returns who carries a function for an account.
        /// </summary>
        /// <param name="identityId">The account.</param>
        /// <param name="function">The function.</param>
        /// <param name="excluded">The accounts that may not decide about the matter.</param>
        /// <returns>The accounts and groups, or why there are none.</returns>
        public ResponsibilityLookup Of(Guid identityId, string function, IReadOnlyCollection<Guid> excluded)
        {
            return _identities.TryGetValue(identityId, out var identity)
                ? Of([identity], function, excluded)
                : Undetermined("applicant");
        }

        /// <summary>
        /// Returns who carries a function in the unit a field of an object names.
        /// </summary>
        /// <param name="object">The object.</param>
        /// <param name="field">The field (<see cref="NamesUnit"/>).</param>
        /// <param name="function">The function.</param>
        /// <param name="excluded">The accounts that may not decide about the matter.</param>
        /// <returns>The accounts and groups, or why there are none.</returns>
        public ResponsibilityLookup Of(ObjectEntity @object, Field field, string function, IReadOnlyCollection<Guid> excluded)
        {
            // who decides does not depend on whether the one asking may read what the field names
            using var unrestricted = CoreHub.SecurityLevelManager?.BeginUnrestricted();

            var data = CoreHub.ValueManager.GetValue(@object.Id, field.Id)?.Data?.Trim();

            if (string.IsNullOrEmpty(data))
            {
                return Undetermined("field.empty");
            }

            if (field.FieldType == FieldType.User)
            {
                var people = Parts(data, ';').Select(Accounts).ToList();

                return people.Any(x => x.Count != 1)
                    ? Undetermined(people.Any(x => x.Count == 0) ? "field.unknown" : "field.ambiguous")
                    : Of([.. people.Select(x => x[0])], function, excluded);
            }

            var named = field.FieldType switch
            {
                FieldType.Reference => [.. Parts(data, ';', ',').Select(Referenced)],
                FieldType.Tag => [.. Parts(data, ',').Select(x => Named(x))],

                // a name may hold the sign that separates several values
                _ => Named(data) is { Count: > 0 } whole ? [whole] : Parts(data, ';').Select(x => Named(x)).ToList()
            };

            return named.Count == 0 || named.Any(x => x.Count != 1)
                ? Undetermined(named.Any(x => x.Count > 1) ? "field.ambiguous" : "field.unknown")
                : Climb(named.Select(x => x[0]), function, excluded);
        }

        /// <summary>
        /// Counts the accounts nobody carries a function for.
        /// </summary>
        /// <param name="function">The function.</param>
        /// <returns>The active accounts without an answer, and all active accounts.</returns>
        public (int Without, int All) Count(string function)
        {
            var active = _identities.Values.Where(x => x.State == IdentityState.Active).ToList();

            return (active.Count(x => Of([x], function, []).Problem is not null), active.Count);
        }

        /// <summary>
        /// Returns the names of who carries a function in an organization itself.
        /// </summary>
        /// <param name="organization">The organization.</param>
        /// <param name="function">The function.</param>
        /// <returns>The names of the accounts and groups that still exist.</returns>
        public IReadOnlyList<string> NamesOf(Organization organization, string function)
        {
            var groups = CoreHub.GroupManager.GetGroups(new Query<Group>()).ToDictionary(x => x.Id, x => x.Name);

            return [.. organization.Responsibilities
                .Where(x => Same(x.Function, function))
                .SelectMany(x => x.IdentityIds.Select(id => _identities.GetValueOrDefault(id)?.Name).Concat(x.GroupIds.Select(groups.GetValueOrDefault)))
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct()];
        }

        /// <summary>
        /// Returns who carries a function for several accounts.
        /// </summary>
        /// <param name="people">The accounts.</param>
        /// <param name="function">The function.</param>
        /// <param name="excluded">The accounts that may not decide about the matter.</param>
        /// <returns>The accounts and groups, or why there are none.</returns>
        private ResponsibilityLookup Of(IReadOnlyList<Identity> people, string function, IReadOnlyCollection<Guid> excluded)
        {
            var units = people.Select(LowestUnits).ToList();

            if (units.Any(x => x.Count == 0))
            {
                return Undetermined("unit");
            }

            // nobody leads themselves, whoever may decide about the matter
            return Climb(units.SelectMany(x => x), function, IsHead(function) ? [.. excluded, .. people.Select(x => x.Id)] : excluded);
        }

        /// <summary>
        /// Returns the units an account belongs to without those above them.
        /// </summary>
        /// <param name="identity">The account.</param>
        /// <returns>The organizations.</returns>
        private List<Organization> LowestUnits(Identity identity)
        {
            var units = OrganizationManager.Belonging(identity, _organizations);
            var above = units.Select(x => x.ParentId).ToHashSet();

            return [.. units.Where(x => !above.Contains(x.Id))];
        }

        /// <summary>
        /// Looks a function up from several units upwards.
        /// </summary>
        /// <param name="units">The units.</param>
        /// <param name="function">The function.</param>
        /// <param name="excluded">The accounts that may not decide about the matter.</param>
        /// <returns>What all units that know an answer agree on, or why there is none.</returns>
        private ResponsibilityLookup Climb(IEnumerable<Organization> units, string function, IReadOnlyCollection<Guid> excluded)
        {
            // a unit without an answer has no say: organizations also serve as mere circles
            // things are shared with
            var found = units
                .DistinctBy(x => x.Id)
                .Select(x => Nearest(x, function, excluded))
                .Where(x => x is not null)
                .ToList();

            if (found.Count == 0)
            {
                return Undetermined("vacant");
            }

            return found.Skip(1).All(x => Agree(x, found[0])) ? found[0] : Undetermined("ambiguous");

            static bool Agree(ResponsibilityLookup left, ResponsibilityLookup right)
            {
                return left.Identities.ToHashSet().SetEquals(right.Identities) && left.Groups.ToHashSet().SetEquals(right.Groups);
            }
        }

        /// <summary>
        /// Returns who carries a function in a unit, else in the nearest one above it.
        /// </summary>
        /// <param name="unit">The unit.</param>
        /// <param name="function">The function.</param>
        /// <param name="excluded">The accounts that may not decide about the matter.</param>
        /// <returns>The accounts and groups, or <see langword="null"/>.</returns>
        private ResponsibilityLookup Nearest(Organization unit, string function, IReadOnlyCollection<Guid> excluded)
        {
            var seen = new HashSet<Guid>();

            for (var current = unit; current is not null && seen.Add(current.Id); current = current.ParentId is Guid id ? _units.GetValueOrDefault(id) : null)
            {
                var carried = current.Responsibilities.Where(x => Same(x.Function, function)).ToList();
                var identities = carried
                    .SelectMany(x => x.IdentityIds)
                    .Distinct()
                    .Where(x => !excluded.Contains(x) && _identities.GetValueOrDefault(x) is { State: IdentityState.Active })
                    .ToList();

                // a group nobody is left in could not decide
                var groups = carried
                    .SelectMany(x => x.GroupIds)
                    .Distinct()
                    .Where(x => _members.TryGetValue(x, out var members) && members.Except(excluded).Any())
                    .ToList();

                if (identities.Count + groups.Count > 0)
                {
                    return new ResponsibilityLookup(identities, groups, null);
                }
            }

            return null;
        }

        /// <summary>
        /// Returns the organizations something is the name or a code of.
        /// </summary>
        /// <param name="texts">The names; one that fits is enough.</param>
        /// <returns>The organizations; more than one when it is not unique.</returns>
        private List<Organization> Named(params string[] texts)
        {
            return [.. _organizations.Where(x => texts.Any(text => !string.IsNullOrWhiteSpace(text) && (Same(x.Name, text) || x.Codes.Any(code => Same(code, text)))))];
        }

        /// <summary>
        /// Returns the organizations a referenced object stands for.
        /// </summary>
        /// <param name="part">The id of the object as it is stored.</param>
        /// <returns>The organizations.</returns>
        private List<Organization> Referenced(string part)
        {
            return Guid.TryParse(part, out var id) && CoreHub.ObjectManager.GetObject(id) is { } target ? Named(target.Key, target.Summary) : Named(part);
        }

        /// <summary>
        /// Returns the accounts a stored value may mean: the one with that id, else all with that
        /// user name, address or name. The forms store the name, so a name two accounts share
        /// stays ambiguous even when it is the user name of one of them.
        /// </summary>
        /// <param name="data">The value of a user field.</param>
        /// <returns>The accounts.</returns>
        private List<Identity> Accounts(string data)
        {
            return Guid.TryParse(data, out var id)
                ? [.. _identities.Values.Where(x => x.Id == id)]
                : [.. _identities.Values.Where(x => Same(x.UserName, data) || Same(x.Email, data) || Same(x.Name, data))];
        }

        /// <summary>
        /// Splits a value into its parts.
        /// </summary>
        /// <param name="data">The value.</param>
        /// <param name="separators">What separates them.</param>
        /// <returns>The parts.</returns>
        private static string[] Parts(string data, params char[] separators)
        {
            return data.Split(separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }

        /// <summary>
        /// Determines whether a function is the head of the unit.
        /// </summary>
        /// <param name="function">The function.</param>
        /// <returns><see langword="true"/> for the head.</returns>
        private static bool IsHead(string function)
        {
            return Same(function, OrganizationResponsibility.Head);
        }

        /// <summary>
        /// Compares two names, ignoring case and surrounding blanks.
        /// </summary>
        /// <param name="left">The one.</param>
        /// <param name="right">The other.</param>
        /// <returns><see langword="true"/> when they are the same.</returns>
        private static bool Same(string left, string right)
        {
            return string.Equals(left?.Trim(), right?.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Answers that nobody could be determined.
        /// </summary>
        /// <param name="problem">The end of the key of the reason.</param>
        /// <returns>The answer.</returns>
        private static ResponsibilityLookup Undetermined(string problem)
        {
            return new ResponsibilityLookup([], [], Prefix + problem);
        }
    }
}
