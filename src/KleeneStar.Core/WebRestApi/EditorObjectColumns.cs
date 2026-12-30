using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebPermission;
using KleeneStar.Core.WebQuickfilter;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WebRestApi
{
    using ObjectEntity = Model.Entities.Object;

    /// <summary>
    /// A column of the editor's object list.
    /// </summary>
    /// <param name="Name">The name as the author wrote it.</param>
    /// <param name="Label">The heading, in the language of the reader.</param>
    /// <param name="Unknown">Whether neither the objects nor the classes the reader may read have
    /// anything of that name.</param>
    public sealed record EditorObjectColumn(string Name, string Label, bool Unknown = false);

    /// <summary>
    /// An object a cell leads to.
    /// </summary>
    /// <param name="Key">The key.</param>
    /// <param name="Summary">The title.</param>
    /// <param name="Uri">The address.</param>
    public sealed record EditorObjectLink(string Key, string Summary, string Uri);

    /// <summary>
    /// What a column shows of one object: one of a text, a moment and links.
    /// </summary>
    /// <param name="Text">The text, in the language of the reader.</param>
    /// <param name="Date">A moment in UTC, which the reader's browser formats.</param>
    /// <param name="Links">The objects a reference names, as far as the reader may read them.</param>
    /// <param name="Tone">The tone of a state, which is drawn as a chip.</param>
    public sealed record EditorObjectCell(string Text = null, string Date = null, IReadOnlyList<EditorObjectLink> Links = null, string Tone = null);

    /// <summary>
    /// The columns an author chose for an object list (<c>ks-list</c>): properties of the object
    /// and fields of its class, by name.
    /// </summary>
    /// <remarks>
    /// The document stores the names, so a list keeps its columns when a field is renamed back or
    /// comes from another class of the same name, and every class is asked for its own field. What
    /// a cell answers is what the object's page prints: a reference names only the targets the
    /// reader may read. A password is never answered, not even that there is one, and neither is
    /// a value of a class whose field values the reader may not read
    /// (<see cref="ContentVisibility.ClassesWithoutFieldValues"/>).
    /// </remarks>
    public sealed class EditorObjectColumns
    {
        /// <summary>
        /// The most columns a list shows.
        /// </summary>
        public const int MaxColumns = 12;

        /// <summary>
        /// The most characters of a text a cell shows.
        /// </summary>
        private const int MaxText = 300;

        /// <summary>
        /// The properties of an object that can be a column. They win over a field of the same
        /// name, as they do in WQL.
        /// </summary>
        private static readonly string[] Properties = ["Key", "Class", "Workspace", "Assignee", "Creator", "Created", "Updated", "State"];

        /// <summary>
        /// What stands between two names in the document, so no name can hold it.
        /// </summary>
        private static readonly char[] Separators = [',', ';'];

        private readonly IRequest _request;
        private readonly Func<ObjectEntity, string> _link;
        private readonly Dictionary<Guid, Dictionary<string, Field>> _fields = [];
        private readonly Dictionary<Guid, string> _accounts = [];
        private readonly Dictionary<Guid, ObjectEntity> _targets = [];
        private readonly IReadOnlyDictionary<(Guid ObjectId, Guid FieldId), string> _data;

        /// <summary>
        /// Gets the columns, in the order the author wrote them.
        /// </summary>
        public IReadOnlyList<EditorObjectColumn> Columns { get; }

        /// <summary>
        /// Reads what the columns show of objects.
        /// </summary>
        /// <param name="columns">The names, separated by commas; blank for no column.</param>
        /// <param name="objects">The objects, as far as the reader may read them.</param>
        /// <param name="request">The request, whose language the texts are answered in.</param>
        /// <param name="link">Returns the address of an object a reference names; that of its page
        /// by default.</param>
        public EditorObjectColumns(string columns, IReadOnlyCollection<ObjectEntity> objects, IRequest request, Func<ObjectEntity, string> link = null)
        {
            _request = request;
            _link = link ?? (x => CoreHub.ObjectKindManager.ResolveDetailUri(x)?.ToString());

            var names = Parse(columns);
            var custom = names.Where(x => !IsProperty(x)).ToList();
            var refused = ContentVisibility.ClassesWithoutFieldValues();

            if (custom.Count > 0)
            {
                foreach (var classId in objects.Select(x => x.ClassId).Distinct())
                {
                    _fields[classId] = FieldsOf(classId, custom);
                }
            }

            var readable = _fields.Where(x => !refused.Contains(x.Key)).SelectMany(x => x.Value.Values).Where(HasValue).ToList();

            _data = readable.Count == 0
                ? new Dictionary<(Guid, Guid), string>()
                : CoreHub.ValueManager.GetData(objects.Where(x => !refused.Contains(x.ClassId)).Select(x => x.Id), readable.Select(x => x.Id).Distinct());

            var references = readable.Where(IsReference).Select(x => x.Id).ToHashSet();
            var targets = _data.Where(x => references.Contains(x.Key.FieldId)).SelectMany(x => ObjectFieldAttributes.ReferencedIds(x.Value) ?? []).Distinct().ToList();

            if (targets.Count > 0)
            {
                _targets = CoreHub.ObjectManager.GetObjects(new Query<ObjectEntity>().Where(x => targets.Contains(x.Id))).ToDictionary(x => x.Id);
            }

            var missing = custom.Where(x => !_fields.Values.Any(f => f.ContainsKey(x))).ToList();
            var elsewhere = missing.Count == 0 ? [] : NamesAnywhere(missing);

            Columns = [.. names.Select(x => IsProperty(x)
                ? new EditorObjectColumn(x, PropertyLabel(x, request))
                : new EditorObjectColumn(x, LabelOf(x), missing.Contains(x) && !elsewhere.Contains(x)))];
        }

        /// <summary>
        /// Reads the names a document stores.
        /// </summary>
        /// <param name="columns">The names, separated by commas; blank for no column.</param>
        /// <returns>The names in their order, each once, as many as a list shows.</returns>
        public static IReadOnlyList<string> Parse(string columns)
        {
            return [.. (columns ?? "")
                .Split(Separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(MaxColumns)];
        }

        /// <summary>
        /// Returns the columns an author can choose: every property of an object, then the fields
        /// that have a value to show, by their heading.
        /// </summary>
        /// <param name="fields">The fields, of one or more classes. Those of the same name are one
        /// column, as every class is asked for its own.</param>
        /// <param name="request">The request, whose language the headings are answered in.</param>
        /// <returns>The columns.</returns>
        public static IReadOnlyList<EditorObjectColumn> Available(IEnumerable<Field> fields, IRequest request)
        {
            var properties = Properties.Select(x => new EditorObjectColumn(x, PropertyLabel(x, request)));
            var columns = fields
                .Where(HasValue)
                .Select(x => new EditorObjectColumn(StoredName(x), x.DisplayName ?? x.Name))
                .Where(x => x.Name is not null && !IsProperty(x.Name))
                .DistinctBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x.Label, StringComparer.CurrentCultureIgnoreCase);

            return [.. properties, .. columns];
        }

        /// <summary>
        /// Returns what the columns show of an object.
        /// </summary>
        /// <param name="item">The object and its state.</param>
        /// <returns>One cell per column, <see langword="null"/> where there is nothing to show.</returns>
        public IReadOnlyList<EditorObjectCell> CellsOf(EditorObjectItem item)
        {
            var @object = item.Object;

            return [.. Columns.Select(x => x.Name.ToLowerInvariant() switch
            {
                "key" => Text(@object.Key),
                "class" => Text(CoreHub.ClassManager.GetClass(@object.ClassId)?.Name),
                "workspace" => Text(CoreHub.WorkspaceManager.GetWorkspace(@object.WorkspaceId)?.Name),
                "assignee" => Text(Account(@object.AssigneeId)),
                "creator" => Text(Account(@object.CreatorId)),
                "created" => Moment(@object.Created),
                "updated" => Moment(@object.Updated),
                "state" => item.Category is null
                    ? null
                    : new EditorObjectCell(ObjectBoardProjection.CategoryLabel(item.Category), Tone: Tone(item.Category)),
                _ => FieldCell(@object, x.Name)
            })];
        }

        /// <summary>
        /// Returns the tone a state is drawn in.
        /// </summary>
        /// <param name="category">The status category.</param>
        /// <returns>The name of the tone.</returns>
        public static string Tone(StatusCategory category)
        {
            return (ObjectBoardProjection.CategoryColorCss(category) ?? "wx-color-secondary").Replace("wx-color-", string.Empty);
        }

        /// <summary>
        /// Returns what a field of an object shows.
        /// </summary>
        /// <param name="object">The object.</param>
        /// <param name="name">The name of the column.</param>
        /// <returns>The cell, or <see langword="null"/> where the object has no such field, no
        /// value, or none the reader may read.</returns>
        private EditorObjectCell FieldCell(ObjectEntity @object, string name)
        {
            if (!_fields.TryGetValue(@object.ClassId, out var fields)
                || !fields.TryGetValue(name, out var field)
                || !_data.TryGetValue((@object.Id, field.Id), out var data)
                || string.IsNullOrWhiteSpace(data))
            {
                return null;
            }

            if (IsReference(field) && ObjectFieldAttributes.ReferencedIds(data) is { } ids)
            {
                var links = ids
                    .Where(_targets.ContainsKey)
                    .Select(x => _targets[x])
                    .Select(x => new EditorObjectLink(x.Key, x.Summary, _link(x)))
                    .ToList();

                return links.Count == 0 ? null : new EditorObjectCell(Links: links);
            }

            var text = field.FieldType is FieldType.Text or FieldType.Multiline or FieldType.RichText
                ? ProseText.ToPlainText(data)
                : ObjectValueFormat.Format(_request, field, data);

            return Text(text?.Length > MaxText ? text[..MaxText].TrimEnd() + "…" : text);
        }

        /// <summary>
        /// Returns the heading of a field: the label the class gives it, or the name.
        /// </summary>
        /// <param name="name">The name of the column.</param>
        /// <returns>The heading.</returns>
        private string LabelOf(string name)
        {
            var field = _fields.Values.Select(x => x.GetValueOrDefault(name)).FirstOrDefault(x => x is not null);

            return field?.DisplayName ?? field?.Name ?? name;
        }

        /// <summary>
        /// Returns the display name of an account.
        /// </summary>
        /// <param name="id">The account, or <see langword="null"/>.</param>
        /// <returns>The name, or <see langword="null"/>.</returns>
        private string Account(Guid? id)
        {
            if (id is not Guid value)
            {
                return null;
            }

            if (!_accounts.TryGetValue(value, out var name))
            {
                var identity = CoreHub.IdentityManager.GetIdentity(value);

                _accounts[value] = name = identity?.Name ?? identity?.UserName;
            }

            return name;
        }

        /// <summary>
        /// Returns the fields of a class the columns name, inherited ones included.
        /// </summary>
        /// <param name="classId">The class.</param>
        /// <param name="names">The names of the columns.</param>
        /// <returns>The fields by the name of their column.</returns>
        private static Dictionary<string, Field> FieldsOf(Guid classId, IReadOnlyList<string> names)
        {
            var fields = ClassFields.Active(classId);

            return names
                .Select(x => (Name: x, Field: fields.FirstOrDefault(f => IsNamed(f, x))))
                .Where(x => x.Field is not null)
                .ToDictionary(x => x.Name, x => x.Field, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Returns the names that are fields of a class whose objects the reader may read, though
        /// of none that is listed: the column is right, there is just nothing in it.
        /// </summary>
        /// <param name="names">The names.</param>
        /// <returns>The names that exist.</returns>
        private static HashSet<string> NamesAnywhere(IReadOnlyList<string> names)
        {
            var fields = CoreHub.FieldManager
                .GetFields(new Query<Field>())
                .Where(x => !x.Deprecated && x.State == FieldState.Active && ContentVisibility.MayReadObjectsOf(x.ClassId))
                .ToList();

            return [.. names.Where(x => fields.Any(f => IsNamed(f, x)))];
        }

        /// <summary>
        /// Returns whether a field carries a name, as it is written in the class or in WQL.
        /// </summary>
        /// <param name="field">The field.</param>
        /// <param name="name">The name.</param>
        /// <returns><see langword="true"/> when it does.</returns>
        private static bool IsNamed(Field field, string name)
        {
            return string.Equals(field.Name?.Trim(), name, StringComparison.OrdinalIgnoreCase)
                || string.Equals(ObjectFieldAttributes.NameOf(field.Name), name, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Returns the name a document stores for a field: its name, or the one WQL writes where
        /// the name holds what separates two of them.
        /// </summary>
        /// <param name="field">The field.</param>
        /// <returns>The name, or <see langword="null"/> for a field that cannot be named.</returns>
        private static string StoredName(Field field)
        {
            var name = field.Name?.Trim();

            return string.IsNullOrEmpty(name) || name.IndexOfAny(Separators) >= 0
                ? ObjectFieldAttributes.NameOf(name)
                : name;
        }

        /// <summary>
        /// Returns the heading of a property of the object.
        /// </summary>
        /// <param name="name">The name of the property.</param>
        /// <param name="request">The request, whose language the heading is answered in.</param>
        /// <returns>The heading.</returns>
        private static string PropertyLabel(string name, IRequest request)
        {
            return I18N.Translate(request, "kleenestar.core:dashboard.widget.column." + name.ToLowerInvariant());
        }

        /// <summary>
        /// Returns whether a name is that of a property of the object.
        /// </summary>
        /// <param name="name">The name.</param>
        /// <returns><see langword="true"/> when it is.</returns>
        public static bool IsProperty(string name)
        {
            return Properties.Contains(name, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Returns whether a field has a value a list can show. The value of a password is not
        /// even read.
        /// </summary>
        /// <param name="field">The field.</param>
        /// <returns><see langword="true"/> when it has.</returns>
        private static bool HasValue(Field field)
        {
            return field.FieldType is not (FieldType.Password or FieldType.Attachment or FieldType.Avatar);
        }

        /// <summary>
        /// Returns whether the values of a field name objects.
        /// </summary>
        /// <param name="field">The field.</param>
        /// <returns><see langword="true"/> for a reference.</returns>
        private static bool IsReference(Field field)
        {
            return field.FieldType is FieldType.Reference or FieldType.CascadingReference;
        }

        /// <summary>
        /// Creates the cell of a text.
        /// </summary>
        /// <param name="value">The text, or <see langword="null"/>.</param>
        /// <returns>The cell, or <see langword="null"/> without a text.</returns>
        private static EditorObjectCell Text(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : new EditorObjectCell(value);
        }

        /// <summary>
        /// Creates the cell of a moment.
        /// </summary>
        /// <param name="value">The moment in UTC.</param>
        /// <returns>The cell.</returns>
        private static EditorObjectCell Moment(DateTime value)
        {
            return new EditorObjectCell(Date: value.ToString("o", CultureInfo.InvariantCulture));
        }
    }
}
