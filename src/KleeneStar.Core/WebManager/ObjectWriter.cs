using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebDataImport;
using KleeneStar.Core.WebQuickfilter;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// What is to be written into an object, as text. A property left <see langword="null"/>
    /// stays as it is; an empty text clears it.
    /// </summary>
    public sealed class ObjectWrite
    {
        /// <summary>
        /// Gets or sets the summary.
        /// </summary>
        public string Summary { get; set; }

        /// <summary>
        /// Gets or sets the description, as plain text or as an editor document.
        /// </summary>
        public string Description { get; set; }

        /// <summary>
        /// Gets or sets the assignee: the name, the e-mail address or the id of an account.
        /// </summary>
        public string Assignee { get; set; }

        /// <summary>
        /// Gets or sets the security level: its name or id.
        /// </summary>
        public string SecurityLevel { get; set; }

        /// <summary>
        /// Gets or sets the values by the name of their field.
        /// </summary>
        public IReadOnlyDictionary<string, string> Values { get; set; } = new Dictionary<string, string>();
    }

    /// <summary>
    /// The refusal of a write: a value, a field or a rule the object does not allow. Nothing
    /// was written.
    /// </summary>
    /// <param name="message">What is wrong.</param>
    public sealed class ObjectWriteException(string message) : InvalidOperationException(message)
    {
    }

    /// <summary>
    /// Creates and changes objects for a caller that has no form: names the fields, checks every
    /// value before anything is written, and writes one commit.
    /// </summary>
    /// <remarks>
    /// The caller's permission is the endpoint's question and is not asked here. The change is
    /// made as the acting identity.
    /// </remarks>
    public static class ObjectWriter
    {
        /// <summary>
        /// Creates an object. It starts in the entry state of its workflows.
        /// </summary>
        /// <param name="class">The class.</param>
        /// <param name="parent">The object it is created below, or <see langword="null"/>.</param>
        /// <param name="write">The content.</param>
        /// <param name="identityId">The acting identity.</param>
        /// <returns>The created object.</returns>
        /// <exception cref="ObjectWriteException">The content is refused.</exception>
        public static ObjectEntity Create(Class @class, ObjectEntity parent, ObjectWrite write, Guid identityId)
        {
            ArgumentNullException.ThrowIfNull(@class);
            ArgumentNullException.ThrowIfNull(write);

            if (@class.IsAbstract || @class.State != ClassState.Active)
            {
                throw new ObjectWriteException($"The class '{@class.Name}' takes no objects.");
            }

            CheckParent(@class, parent);

            if (string.IsNullOrWhiteSpace(write.Summary))
            {
                throw new ObjectWriteException("A summary is required.");
            }

            using var held = ObjectWriteRules.HoldUnique(@class.Id);
            var values = Convert(@class.Id, null, write.Values);
            var level = write.SecurityLevel is null
                ? CoreHub.SecurityLevelManager.GetDefaultSecurityLevel(@class.Id) is { } standard && CoreHub.SecurityLevelManager.IsCleared(identityId, standard.Id) ? standard.Id : null
                : ResolveSecurityLevel(@class.Id, null, write.SecurityLevel, identityId);
            var id = Guid.NewGuid();
            var now = DateTime.UtcNow;
            var @object = new ObjectEntity(id)
            {
                WorkspaceId = @class.WorkspaceId,
                ClassId = @class.Id,
                ParentId = parent?.Id,
                Summary = write.Summary.Trim(),
                Description = write.Description ?? string.Empty,
                Icon = CoreHub.HttpServerContext is null ? null : CoreHub.GenerateIcon(id),
                State = WorkspaceState.Active,
                AssigneeId = ResolveAssignee(write.Assignee),
                SecurityLevelId = level,
                CreatorId = identityId == Guid.Empty ? null : identityId,
                UpdaterId = identityId == Guid.Empty ? null : identityId,
                Created = now,
                Updated = now
            };

            @object.Key = CoreHub.ObjectManager.NextObjectKey(@class.WorkspaceId);

            using (CoreHub.CommitManager.BeginCommit(@object.Id, CommitType.Created, identityId))
            {
                CoreHub.ObjectManager.Add(@object);

                foreach (var (field, value) in values.Where(x => x.Value.Length > 0))
                {
                    Store(@object.Id, field.Id, value);
                }

                WorkflowStart.Apply(@object);
            }

            return @object;
        }

        /// <summary>
        /// Checks a change without making it, and says what it would do.
        /// </summary>
        /// <param name="object">The object.</param>
        /// <param name="write">The change.</param>
        /// <param name="identityId">The acting identity.</param>
        /// <returns>The names of the attributes that would change.</returns>
        /// <exception cref="ObjectWriteException">The change is refused.</exception>
        public static IReadOnlyList<string> Preview(ObjectEntity @object, ObjectWrite write, Guid identityId)
        {
            return Plan(@object, write, identityId).Changes;
        }

        /// <summary>
        /// Changes an object, provided it is still at the revision the change was made on.
        /// </summary>
        /// <param name="object">The object.</param>
        /// <param name="write">The change.</param>
        /// <param name="expected">The revision the caller read.</param>
        /// <param name="identityId">The acting identity.</param>
        /// <returns>The names of the attributes that changed.</returns>
        /// <exception cref="ObjectWriteException">The change is refused.</exception>
        /// <exception cref="ObjectVersionConflictException">The object was changed meanwhile.</exception>
        public static IReadOnlyList<string> Update(ObjectEntity @object, ObjectWrite write, int expected, Guid identityId)
        {
            var head = CoreHub.CommitManager.GetHeadNumber(@object.Id);

            if (head != expected)
            {
                throw new ObjectVersionConflictException(@object.Id, expected, head);
            }

            // read after the revision was compared: the scope below compares it once more, in
            // the transaction, so nothing read in between can be overwritten
            var current = CoreHub.ObjectManager.GetObject(@object.Id) ?? throw new ObjectWriteException("The object does not exist.");

            using var held = ObjectWriteRules.HoldUnique(current.ClassId);
            var plan = Plan(current, write, identityId);

            if (plan.Changes.Count == 0)
            {
                return [];
            }

            using (var scope = CoreHub.CommitManager.BeginCommit(current.Id, CommitType.Updated, identityId))
            {
                scope.ExpectedNumber = expected;

                foreach (var (field, value) in plan.Values)
                {
                    Store(current.Id, field.Id, value);
                }

                current.Summary = plan.Summary;
                current.Description = plan.Description;
                current.AssigneeId = plan.AssigneeId;
                current.SecurityLevelId = plan.SecurityLevelId;
                current.UpdaterId = identityId == Guid.Empty ? current.UpdaterId : identityId;
                current.Updated = DateTime.UtcNow;

                // the navigation properties of a read would override the ids just set
                current.Assignee = null;
                current.Updater = null;
                current.SecurityLevel = null;

                CoreHub.ObjectManager.Update(current);
            }

            return plan.Changes;
        }

        /// <summary>
        /// Works out what a change comes to.
        /// </summary>
        /// <param name="object">The object.</param>
        /// <param name="write">The change.</param>
        /// <param name="identityId">The acting identity.</param>
        /// <returns>The state after the change and the names of what differs.</returns>
        private static ChangePlan Plan(ObjectEntity @object, ObjectWrite write, Guid identityId)
        {
            ArgumentNullException.ThrowIfNull(@object);
            ArgumentNullException.ThrowIfNull(write);

            if (write.Summary is not null && string.IsNullOrWhiteSpace(write.Summary))
            {
                throw new ObjectWriteException("A summary is required.");
            }

            var stored = CoreHub.ValueManager.GetValues(@object.Id)
                .GroupBy(x => x.FieldId)
                .ToDictionary(x => x.Key, x => x.First().Data ?? string.Empty);
            var values = Convert(@object.ClassId, @object, write.Values)
                .Where(x => !string.Equals(stored.GetValueOrDefault(x.Key.Id, string.Empty), x.Value, StringComparison.Ordinal))
                .ToDictionary(x => x.Key, x => x.Value);
            var plan = new ChangePlan
            (
                write.Summary?.Trim() ?? @object.Summary,
                write.Description is null ? @object.Description : ProseText.ForStorage(write.Description),
                write.Assignee is null ? @object.AssigneeId : ResolveAssignee(write.Assignee),
                write.SecurityLevel is null ? @object.SecurityLevelId : ResolveSecurityLevel(@object.ClassId, @object.SecurityLevelId, write.SecurityLevel, identityId),
                values,
                [.. values.Keys.Select(x => x.Name)]
            );

            void Note(bool changed, string name)
            {
                if (changed)
                {
                    plan.Changes.Add(name);
                }
            }

            Note(plan.Summary != @object.Summary, nameof(ObjectEntity.Summary));
            Note((plan.Description ?? string.Empty) != (@object.Description ?? string.Empty), nameof(ObjectEntity.Description));
            Note(plan.AssigneeId != @object.AssigneeId, nameof(ObjectEntity.Assignee));
            Note(plan.SecurityLevelId != @object.SecurityLevelId, nameof(ObjectEntity.SecurityLevel));

            return plan;
        }

        /// <summary>
        /// Checks that an object of a class may be created below another object.
        /// </summary>
        /// <param name="class">The class.</param>
        /// <param name="parent">The parent, or <see langword="null"/>.</param>
        private static void CheckParent(Class @class, ObjectEntity parent)
        {
            if (parent is null)
            {
                return;
            }

            if (parent.WorkspaceId != @class.WorkspaceId)
            {
                throw new ObjectWriteException("The parent belongs to another workspace.");
            }

            if (!ObjectWriteRules.MayBeParent(parent.Id))
            {
                throw new ObjectWriteException("No object can be created below this parent.");
            }

            if (CoreHub.ClassManager.GetClass(parent.ClassId)?.AllowedChildren is { Count: > 0 } allowed && allowed.All(x => x.Id != @class.Id))
            {
                throw new ObjectWriteException($"The parent takes no objects of the class '{@class.Name}'.");
            }
        }

        /// <summary>
        /// Turns the texts of a write into stored values, and checks them.
        /// </summary>
        /// <param name="classId">The class of the object.</param>
        /// <param name="object">The object, or <see langword="null"/> for a new one.</param>
        /// <param name="texts">The texts by field name.</param>
        /// <returns>The stored values by field; empty clears the field.</returns>
        private static Dictionary<Field, string> Convert(Guid classId, ObjectEntity @object, IReadOnlyDictionary<string, string> texts)
        {
            var fields = ClassFields.Active(classId);
            var values = new Dictionary<Field, string>();

            foreach (var (name, text) in texts ?? new Dictionary<string, string>())
            {
                var field = fields.FirstOrDefault(x => string.Equals(x.Name, name?.Trim(), StringComparison.OrdinalIgnoreCase))
                    ?? throw new ObjectWriteException($"The class has no field '{name}'.");

                values[field] = Convert(field, @object, text);
            }

            foreach (var field in fields.Where(x => x.FieldType != FieldType.Workflow))
            {
                var given = values.TryGetValue(field, out var value);

                if (field.Required && (given ? value.Length == 0 : @object is null))
                {
                    throw new ObjectWriteException($"The field '{field.Name}' is required.");
                }

                if (given && ObjectWriteRules.IsTaken(field, value, @object?.Id ?? Guid.Empty))
                {
                    throw new ObjectWriteException($"The value of the field '{field.Name}' is already used by another object.");
                }
            }

            if (ReferenceFilter.Refused(classId, @object?.Id ?? Guid.Empty, values.ToDictionary(x => x.Key.Id, x => x.Value)).FirstOrDefault() is { } refused)
            {
                var sources = ReferenceFilter.SourceNames(refused.Wql);

                throw new ObjectWriteException($"The value of the field '{refused.Name}' is not among the objects the field offers"
                    + (sources.Count == 0 ? "." : $" for the value of {string.Join(", ", sources.Select(x => $"'{x}'"))}; write these fields together."));
            }

            return values;
        }

        /// <summary>
        /// Turns one text into the stored value of a field.
        /// </summary>
        /// <param name="field">The field.</param>
        /// <param name="object">The object, or <see langword="null"/> for a new one.</param>
        /// <param name="text">The text.</param>
        /// <returns>The stored value.</returns>
        private static string Convert(Field field, ObjectEntity @object, string text)
        {
            var value = text?.Trim() ?? string.Empty;

            if (field.FieldType == FieldType.Workflow)
            {
                throw new ObjectWriteException($"The field '{field.Name}' is a workflow state; it changes through a transition.");
            }

            if (field.FieldType == FieldType.CascadingReference)
            {
                using var db = ModelHub.CreateDbContext();

                var previous = @object is null ? null : CoreHub.ValueManager.GetValue(@object.Id, field.Id)?.Data;

                return ObjectWriteRules.IsReferencePath(db, field, value, previous)
                    ? string.Join(";", CascadingReference.ReadPath(value) ?? [])
                    : throw new ObjectWriteException($"The value of the field '{field.Name}' is no complete path of its levels.");
            }

            if (!ImportValueConverter.Supports(field))
            {
                throw new ObjectWriteException($"The field '{field.Name}' of the type {field.FieldType} cannot be written this way.");
            }

            // the user fields of the forms store the name of the account
            if (field.FieldType == FieldType.User && value.Length > 0)
            {
                var parts = field.Cardinality == FieldCardinality.Multiple
                    ? value.Split([';', ','], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                    : [value];

                return string.Join(";", parts.Select(x => ResolveIdentity(x).Name));
            }

            try
            {
                return ImportValueConverter.Convert(field, value);
            }
            catch (ImportException)
            {
                var options = field.Options is { Count: > 0 } ? $" Allowed: {string.Join(", ", field.Options)}." : string.Empty;

                throw new ObjectWriteException($"The field '{field.Name}' ({field.FieldType}) does not take the value '{value}'.{options}");
            }
        }

        /// <summary>
        /// Resolves the assignee of a write.
        /// </summary>
        /// <param name="text">The account; empty for nobody.</param>
        /// <returns>The id, or <see langword="null"/>.</returns>
        private static Guid? ResolveAssignee(string text)
        {
            return string.IsNullOrWhiteSpace(text) ? null : ResolveIdentity(text).Id;
        }

        /// <summary>
        /// Resolves an account by name, e-mail address or id.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <returns>The active account.</returns>
        private static Identity ResolveIdentity(string text)
        {
            var identity = Guid.TryParse(text, out var id) ? CoreHub.IdentityManager.GetIdentity(id) : IdentityResolver.Resolve(text);

            return identity is { State: IdentityState.Active }
                ? identity
                : throw new ObjectWriteException($"There is no active account '{text}'.");
        }

        /// <summary>
        /// Resolves the security level of a write.
        /// </summary>
        /// <param name="classId">The class of the object.</param>
        /// <param name="current">The level the object has.</param>
        /// <param name="text">The name or id of the level; empty for none.</param>
        /// <param name="identityId">The acting identity.</param>
        /// <returns>The level, or <see langword="null"/>.</returns>
        private static Guid? ResolveSecurityLevel(Guid classId, Guid? current, string text, Guid identityId)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            var level = CoreHub.SecurityLevelManager.GetAssignableSecurityLevels(classId, identityId)
                .FirstOrDefault(x => string.Equals(x.Name, text.Trim(), StringComparison.OrdinalIgnoreCase) || x.Id.ToString() == text.Trim());

            return level is not null && ObjectWriteRules.MayAssignSecurityLevel(classId, current, level.Id, identityId)
                ? level.Id
                : throw new ObjectWriteException($"The security level '{text}' cannot be set on this object.");
        }

        /// <summary>
        /// Writes one value of an object into the open commit.
        /// </summary>
        /// <param name="objectId">The object.</param>
        /// <param name="fieldId">The field.</param>
        /// <param name="data">The value.</param>
        private static void Store(Guid objectId, Guid fieldId, string data)
        {
            var existing = CoreHub.ValueManager.GetValue(objectId, fieldId);

            if (existing is not null)
            {
                existing.Data = data;
                existing.Updated = DateTime.UtcNow;
                CoreHub.ValueManager.Update(existing);
            }
            else if (data.Length > 0)
            {
                CoreHub.ValueManager.Add(new Value { ObjectId = objectId, FieldId = fieldId, Data = data, Created = DateTime.UtcNow, Updated = DateTime.UtcNow });
            }
        }

        /// <summary>
        /// The state of an object after a change.
        /// </summary>
        /// <param name="Summary">The summary.</param>
        /// <param name="Description">The description.</param>
        /// <param name="AssigneeId">The assignee.</param>
        /// <param name="SecurityLevelId">The security level.</param>
        /// <param name="Values">The values that differ.</param>
        /// <param name="Changes">The names of what differs.</param>
        private sealed record ChangePlan(string Summary, string Description, Guid? AssigneeId, Guid? SecurityLevelId, Dictionary<Field, string> Values, List<string> Changes);
    }
}
