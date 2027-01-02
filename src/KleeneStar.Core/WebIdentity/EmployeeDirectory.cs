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
    /// Which class holds the employees of the installation, and which of its fields name the
    /// account and the line manager.
    /// </summary>
    public sealed class EmployeeDirectorySettings
    {
        /// <summary>
        /// Gets or sets the class of the employees.
        /// </summary>
        public Guid ClassId { get; set; }

        /// <summary>
        /// Gets or sets the field of the type user that links an employee to an account.
        /// </summary>
        public Guid AccountFieldId { get; set; }

        /// <summary>
        /// Gets or sets the field of the type user that names the line manager.
        /// </summary>
        public Guid ManagerFieldId { get; set; }
    }

    /// <summary>
    /// The employee record of an account, or why there is none.
    /// </summary>
    /// <param name="Object">The record, or <see langword="null"/>.</param>
    /// <param name="Problem">The internationalization key of the reason, or <see langword="null"/>.</param>
    public sealed record EmployeeLookup(ObjectEntity Object, string Problem);

    /// <summary>
    /// The line manager of an account, or why none could be determined.
    /// </summary>
    /// <param name="Identity">The account of the manager, or <see langword="null"/>.</param>
    /// <param name="Problem">The internationalization key of the reason, or <see langword="null"/>.</param>
    public sealed record SupervisorLookup(Identity Identity, string Problem);

    /// <summary>
    /// The employee records of the installation as far as the core needs them: whose record an
    /// account is linked to, and who manages that person.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The employees are ordinary objects of a class an administrator of the installation named
    /// (<em>Settings → Employees</em>). It is never found by its name: anybody who may create a
    /// class could otherwise decide who approves for others.
    /// </para>
    /// <para>
    /// A user field stores the name of an account, and names are not unique. Nothing here is
    /// guessed: two records for one account, a name two accounts share, a missing or inactive
    /// manager end without an answer and with the reason, so the caller can ask a person instead.
    /// Archived records and records in a closing state (an employee who left) do not count.
    /// </para>
    /// </remarks>
    public static class EmployeeDirectory
    {
        private const string PluginId = "kleenestar.core";
        private const string SettingName = "employees";
        private const string Prefix = "kleenestar.core:employee.problem.";

        /// <summary>
        /// Gets what the administrator chose, or <see langword="null"/> when there is no
        /// directory.
        /// </summary>
        public static EmployeeDirectorySettings Settings => CoreHub.PluginSettingManager.Get<EmployeeDirectorySettings>(PluginId, SettingName);

        /// <summary>
        /// Saves which class holds the employees.
        /// </summary>
        /// <param name="settings">The class and its fields, or <see langword="null"/> to do
        /// without a directory.</param>
        /// <param name="identityId">The administrator.</param>
        /// <exception cref="ArgumentException">A field does not belong to the class or names no
        /// account.</exception>
        public static void Save(EmployeeDirectorySettings settings, Guid identityId)
        {
            if (settings is null)
            {
                CoreHub.PluginSettingManager.Remove(PluginId, SettingName);

                return;
            }

            if (Validate(settings) is { } problem)
            {
                throw new ArgumentException(problem, nameof(settings));
            }

            CoreHub.PluginSettingManager.Set(PluginId, SettingName, settings, identityId);
        }

        /// <summary>
        /// Checks a choice: the class exists, both fields are its own, hold an account each and
        /// are not the same.
        /// </summary>
        /// <param name="settings">The class and its fields.</param>
        /// <returns>The internationalization key of the problem, or <see langword="null"/>.</returns>
        public static string Validate(EmployeeDirectorySettings settings)
        {
            if (settings is null || CoreHub.ClassManager.GetClass(settings.ClassId) is null)
            {
                return "kleenestar.core:setting.employees.class.missing";
            }

            var people = PersonFields(settings.ClassId).Select(x => x.Id).ToHashSet();

            if (!people.Contains(settings.AccountFieldId))
            {
                return "kleenestar.core:setting.employees.account.missing";
            }

            return !people.Contains(settings.ManagerFieldId) || settings.ManagerFieldId == settings.AccountFieldId
                ? "kleenestar.core:setting.employees.manager.missing"
                : null;
        }

        /// <summary>
        /// Returns the fields of a class that name one account.
        /// </summary>
        /// <param name="classId">The class.</param>
        /// <returns>The fields.</returns>
        public static IReadOnlyList<Field> PersonFields(Guid classId)
        {
            return [.. ClassFields.Active(classId).Where(x => x.FieldType == FieldType.User && x.Cardinality != FieldCardinality.Multiple)];
        }

        /// <summary>
        /// Returns the employee record linked to an account.
        /// </summary>
        /// <param name="identityId">The account.</param>
        /// <returns>The record, or why there is none.</returns>
        public static EmployeeLookup FindEmployee(Guid identityId)
        {
            var settings = Settings;

            if (settings is null || Validate(settings) is not null)
            {
                return new EmployeeLookup(null, Prefix + "unconfigured");
            }

            var identities = Accounts();

            if (identities.FirstOrDefault(x => x.Id == identityId) is not { } identity)
            {
                return new EmployeeLookup(null, Prefix + "applicant");
            }

            // who manages whom decides an approval whether or not the caller may read the record
            using var unrestricted = CoreHub.SecurityLevelManager?.BeginUnrestricted();

            // the field may be inherited, and then other classes keep their records in it as well
            var classes = EmployeeClasses(settings.ClassId);
            var named = CoreHub.ValueManager
                .GetValues(new Query<Value>().Where(x => x.FieldId == settings.AccountFieldId && x.Data != null && x.Data != ""))
                .Where(x => Matches(x.Data, identity))
                .Select(x => (x.Data, Object: CoreHub.ObjectManager.GetObject(x.ObjectId)))
                .Where(x => x.Object is not null && classes.Contains(x.Object.ClassId))
                .ToList();

            // the record may name the account by a name somebody else has as well
            if (named.Any(x => Find(x.Data, identities).Count > 1))
            {
                return new EmployeeLookup(null, Prefix + "ambiguous");
            }

            var records = named
                .Select(x => x.Object)
                .Where(x => x.State != WorkspaceState.Archived && !IsClosed(x))
                .DistinctBy(x => x.Id)
                .ToList();

            return records.Count switch
            {
                0 => new EmployeeLookup(null, Prefix + "missing"),
                1 => new EmployeeLookup(records[0], null),
                _ => new EmployeeLookup(null, Prefix + "ambiguous")
            };
        }

        /// <summary>
        /// Counts the accounts an approval finds an employee record for: linked to exactly one
        /// that counts.
        /// </summary>
        /// <param name="accounts">The accounts to count.</param>
        /// <returns>The number of linked accounts.</returns>
        public static int CountLinked(IReadOnlyCollection<Identity> accounts)
        {
            var settings = Settings;

            if (settings is null || Validate(settings) is not null)
            {
                return 0;
            }

            // a figure for the administrators, which names nobody
            using var unrestricted = CoreHub.SecurityLevelManager?.BeginUnrestricted();

            var identities = Accounts();
            var wanted = accounts.Select(x => x.Id).ToHashSet();
            var classes = EmployeeClasses(settings.ClassId);

            return CoreHub.ValueManager
                .GetValues(new Query<Value>().Where(x => x.FieldId == settings.AccountFieldId && x.Data != null && x.Data != ""))
                .Select(x => (x.ObjectId, Found: Find(x.Data, identities)))
                .Where(x => x.Found.Count == 1 && wanted.Contains(x.Found[0].Id))
                .GroupBy(x => x.Found[0].Id)
                .Count(x => x.Select(y => CoreHub.ObjectManager.GetObject(y.ObjectId)).Count(y => y is not null && classes.Contains(y.ClassId) && y.State != WorkspaceState.Archived && !IsClosed(y)) == 1);
        }

        /// <summary>
        /// Returns the classes whose objects are employee records: the chosen one and those
        /// derived from it in its own workspace. A class derived from it elsewhere does not
        /// count, or whoever may create one would decide who approves for others.
        /// </summary>
        /// <param name="classId">The chosen class.</param>
        /// <returns>The ids of the classes.</returns>
        private static HashSet<Guid> EmployeeClasses(Guid classId)
        {
            var workspaceId = CoreHub.ClassManager.GetClass(classId)?.WorkspaceId;

            return [classId, .. ClassInheritance.Descendants(classId).Where(x => x.WorkspaceId == workspaceId).Select(x => x.Id)];
        }

        /// <summary>
        /// Returns the line manager of an account.
        /// </summary>
        /// <param name="identityId">The account.</param>
        /// <returns>The active account of the manager, or why none could be determined.</returns>
        public static SupervisorLookup FindSupervisor(Guid identityId)
        {
            var employee = FindEmployee(identityId);

            if (employee.Object is null)
            {
                return new SupervisorLookup(null, employee.Problem);
            }

            using var unrestricted = CoreHub.SecurityLevelManager?.BeginUnrestricted();

            var manager = CoreHub.ValueManager.GetValue(employee.Object.Id, Settings.ManagerFieldId)?.Data;

            if (string.IsNullOrWhiteSpace(manager))
            {
                return new SupervisorLookup(null, Prefix + "manager.missing");
            }

            var found = Find(manager, Accounts());

            if (found.Count != 1)
            {
                return new SupervisorLookup(null, Prefix + (found.Count == 0 ? "manager.unknown" : "manager.ambiguous"));
            }

            if (found[0].State != IdentityState.Active)
            {
                return new SupervisorLookup(null, Prefix + "manager.inactive");
            }

            return found[0].Id == identityId
                ? new SupervisorLookup(null, Prefix + "manager.self")
                : new SupervisorLookup(found[0], null);
        }

        /// <summary>
        /// Returns the accounts a stored value may mean: the one with that id, user name or
        /// address, else all with that name.
        /// </summary>
        /// <param name="data">The value of a user field.</param>
        /// <param name="identities">The accounts.</param>
        /// <returns>The accounts; more than one when the name is not unique.</returns>
        private static IReadOnlyList<Identity> Find(string data, IReadOnlyList<Identity> identities)
        {
            var value = data.Trim();

            bool Same(string text) => string.Equals(text?.Trim(), value, StringComparison.OrdinalIgnoreCase);

            if (Guid.TryParse(value, out var id))
            {
                return [.. identities.Where(x => x.Id == id)];
            }

            // the forms store the name, so a name two accounts share stays ambiguous even when
            // it is the user name of one of them
            return [.. identities.Where(x => Same(x.UserName) || Same(x.Email) || Same(x.Name))];
        }

        /// <summary>
        /// Determines whether a stored value names an account.
        /// </summary>
        /// <param name="data">The value of a user field.</param>
        /// <param name="identity">The account.</param>
        /// <returns><see langword="true"/> when it does, possibly not alone.</returns>
        private static bool Matches(string data, Identity identity)
        {
            return Find(data, [identity]).Count > 0;
        }

        /// <summary>
        /// Determines whether a record is in a state that closes it.
        /// </summary>
        /// <param name="object">The record.</param>
        /// <returns><see langword="true"/> for an employee who left.</returns>
        private static bool IsClosed(ObjectEntity @object)
        {
            var field = ClassFields.Active(@object.ClassId).FirstOrDefault(x => x.FieldType == FieldType.Workflow && x.WorkflowId is not null);

            if (field is null || CoreHub.WorkflowManager.GetWorkflowWithStructure(field.WorkflowId.Value) is not { } workflow)
            {
                return false;
            }

            return ObjectRelationWorkflowRules.IsClosing(CoreHub.WorkflowManager.ResolveStatus(workflow, CoreHub.ValueManager.GetValue(@object.Id, field.Id)?.Data));
        }

        /// <summary>
        /// Returns the accounts of the installation, the inactive ones included: a manager who
        /// left is told apart from one nobody knows.
        /// </summary>
        /// <returns>The accounts.</returns>
        private static List<Identity> Accounts()
        {
            return [.. CoreHub.IdentityManager.GetIdentities(new Query<Identity>())];
        }
    }
}
