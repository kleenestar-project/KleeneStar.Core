using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebPermission;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WebRestApi
{
    using ObjectEntity = Model.Entities.Object;

    /// <summary>
    /// What the settings of an editor add-on look for.
    /// </summary>
    /// <param name="Search">The text typed, or blank for the first entries.</param>
    /// <param name="Value">What is chosen already, as the document stores it; named in the answer
    /// whatever the search is.</param>
    /// <param name="Workspace">The key of the workspace the other settings name, or blank.</param>
    /// <param name="Class">The name of the class the other settings name, or blank.</param>
    /// <param name="Kind">The object kind the other settings name; blank or "any" for every kind.</param>
    /// <param name="Object">The key or the id of the page the add-on stands on, or blank.</param>
    public sealed record EditorChoiceQuery
    (
        string Search = null,
        string Value = null,
        string Workspace = null,
        string Class = null,
        string Kind = null,
        string Object = null
    );

    /// <summary>
    /// An entry an author can choose in the settings of an add-on.
    /// </summary>
    /// <param name="Value">What the document stores.</param>
    /// <param name="Text">What the author reads.</param>
    /// <param name="Image">The address of its icon, or <see langword="null"/>.</param>
    /// <param name="Group">The heading it stands under, or <see langword="null"/>.</param>
    public sealed record EditorChoice(string Value, string Text, string Image = null, string Group = null);

    /// <summary>
    /// Finds what the settings of the editor add-ons name - objects, pages, workspaces, classes and
    /// columns - so an author picks them from a search instead of typing keys and names.
    /// </summary>
    /// <remarks>
    /// The documents store keys and names, as they did when these were typed: a choice changes how
    /// a setting is found, not what it is. What is chosen already is answered under the value the
    /// document holds, whatever its casing, and one that is not found is left out, so the dialog
    /// shows it as it is written.
    /// <para>
    /// Everything is read as the author may read it: objects through <c>ObjectManager</c>, the
    /// others narrowed by <see cref="ContentVisibility"/>. A name nobody may see is not offered.
    /// </para>
    /// </remarks>
    public static class EditorChoices
    {
        /// <summary>
        /// The most entries answered; the search finds the others.
        /// </summary>
        public const int MaxChoices = 50;

        /// <summary>
        /// The most objects the author opened last that lead the entries.
        /// </summary>
        private const int MaxRecent = 20;

        /// <summary>
        /// The visits looked through for them, which are of every kind.
        /// </summary>
        private const int RecentScan = 200;

        /// <summary>
        /// Finds objects by key or title: without a search the ones the author opened last, then
        /// the ones changed last.
        /// </summary>
        /// <param name="query">What is looked for.</param>
        /// <param name="identityId">The author, <see cref="Guid.Empty"/> for nobody.</param>
        /// <param name="pages">Whether only pages are offered whose content can stand in another
        /// one, without the page the add-on stands on.</param>
        /// <returns>The entries; their value is the key.</returns>
        public static IReadOnlyList<EditorChoice> Objects(EditorChoiceQuery query, Guid identityId, bool pages = false)
        {
            var chosen = CoreHub.ObjectManager.GetObjectByKey(query.Value?.Trim());
            var edited = pages ? EditorAddonApi.Find(query.Object) : null;
            var search = query.Search?.Trim();
            var found = string.IsNullOrEmpty(search)
                ? Recent(identityId, pages).Concat(Read(Active(pages)))
                : Addressed(search).Concat(Read(Active(pages)
                    .And(new Query<ObjectEntity>()
                        .WhereContainsIgnoreCase(x => x.Summary, search)
                        .Or(new Query<ObjectEntity>().WhereContainsIgnoreCase(x => x.Key, search)))));

            return Answer
            (
                chosen is null ? [] : [Choice(chosen, query.Value.Trim())],
                found
                    .Where(x => x.Id != chosen?.Id && x.Id != edited?.Id && (!pages || EditorInclude.IsPage(x)))
                    .DistinctBy(x => x.Id)
                    .Select(x => Choice(x, x.Key))
            );
        }

        /// <summary>
        /// Finds workspaces by name or key, the archived ones last.
        /// </summary>
        /// <param name="query">What is looked for.</param>
        /// <param name="request">The request, whose language the headings are answered in.</param>
        /// <returns>The entries; their value is the key.</returns>
        public static IReadOnlyList<EditorChoice> Workspaces(EditorChoiceQuery query, IRequest request)
        {
            var value = query.Value?.Trim();
            var workspaces = CoreHub.WorkspaceManager
                .GetWorkspaces(ContentVisibility.Restrict(new Query<Workspace>()))
                .Where(x => !string.IsNullOrWhiteSpace(x.Key))
                .ToList();
            var chosen = workspaces.FirstOrDefault(x => Same(x.Key, value));

            EditorChoice Choice(Workspace workspace, string key, string group = null)
            {
                return new EditorChoice(key, $"{workspace.Name} ({workspace.Key})", workspace.Icon?.Uri?.ToString(), group);
            }

            return Answer
            (
                chosen is null ? [] : [Choice(chosen, value)],
                workspaces
                    .Where(x => x != chosen && (Contains(x.Name, query.Search) || Contains(x.Key, query.Search)))
                    .OrderBy(x => x.State != WorkspaceState.Active)
                    .ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
                    .Select(x => Choice(x, x.Key, x.State == WorkspaceState.Active ? null : Archived(request)))
            );
        }

        /// <summary>
        /// Finds classes by name, in the workspace and of the kind the other settings name, the
        /// archived ones last. A name several workspaces use is offered once, because a filter
        /// means all of them.
        /// </summary>
        /// <param name="query">What is looked for.</param>
        /// <param name="request">The request, whose language the headings are answered in.</param>
        /// <returns>The entries; their value is the name.</returns>
        public static IReadOnlyList<EditorChoice> Classes(EditorChoiceQuery query, IRequest request)
        {
            var value = query.Value?.Trim();
            var names = ClassesOf(query)
                .GroupBy(x => x.Name.Trim(), StringComparer.OrdinalIgnoreCase)
                .Select(x => (Name: x.Key, Icon: x.First().Icon?.Uri?.ToString(), Active: x.Any(c => c.State == ClassState.Active)))
                .ToList();

            return Answer
            (
                names.Where(x => Same(x.Name, value)).Select(x => new EditorChoice(value, x.Name, x.Icon)),
                names
                    .Where(x => !Same(x.Name, value) && Contains(x.Name, query.Search))
                    .OrderBy(x => !x.Active)
                    .ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
                    .Select(x => new EditorChoice(x.Name, x.Name, x.Icon, x.Active ? null : Archived(request)))
            );
        }

        /// <summary>
        /// Finds what a list can show as a column: the properties of an object, then the fields of
        /// the classes the other settings select.
        /// </summary>
        /// <param name="query">What is looked for; its value names several columns.</param>
        /// <param name="request">The request, whose language the entries are answered in.</param>
        /// <returns>The entries; their value is the name of the column.</returns>
        public static IReadOnlyList<EditorChoice> Columns(EditorChoiceQuery query, IRequest request)
        {
            var chosen = EditorObjectColumns.Parse(query.Value);
            var refused = ContentVisibility.ClassesWithoutFieldValues();
            var classes = ClassesOf(query)
                .Where(x => !refused.Contains(x.Id) && (string.IsNullOrWhiteSpace(query.Class) || Same(x.Name, query.Class.Trim())))
                .ToList();
            var fields = string.IsNullOrWhiteSpace(query.Class)
                ? FieldsOf(classes)
                : classes.SelectMany(x => ClassFields.Active(x.Id));
            var columns = EditorObjectColumns.Available(fields, request);

            EditorChoice Choice(EditorObjectColumn column, string name, string group = null)
            {
                return new EditorChoice(name, column.Label, Group: group);
            }

            string Group(EditorObjectColumn column)
            {
                return I18N.Translate(request, EditorObjectColumns.IsProperty(column.Name)
                    ? "kleenestar.core:editor.choices.properties"
                    : "kleenestar.core:editor.choices.fields");
            }

            return Answer
            (
                chosen.Select(x => (Name: x, Column: columns.FirstOrDefault(c => Same(c.Name, x)))).Where(x => x.Column is not null).Select(x => Choice(x.Column, x.Name)),
                columns
                    .Where(x => !chosen.Contains(x.Name, StringComparer.OrdinalIgnoreCase))
                    .Where(x => Contains(x.Label, query.Search) || Contains(x.Name, query.Search))
                    .Select(x => Choice(x, x.Name, Group(x)))
            );
        }

        /// <summary>
        /// Joins what is chosen and what is found, cut after the most entries.
        /// </summary>
        /// <param name="chosen">What is chosen already.</param>
        /// <param name="found">What the search finds beside it.</param>
        /// <returns>The entries.</returns>
        private static IReadOnlyList<EditorChoice> Answer(IEnumerable<EditorChoice> chosen, IEnumerable<EditorChoice> found)
        {
            return [.. chosen, .. found.Take(MaxChoices)];
        }

        /// <summary>
        /// Creates the entry of an object.
        /// </summary>
        /// <param name="object">The object.</param>
        /// <param name="key">The key as the document stores it.</param>
        /// <returns>The entry.</returns>
        private static EditorChoice Choice(ObjectEntity @object, string key)
        {
            return new EditorChoice
            (
                key,
                string.IsNullOrWhiteSpace(@object.Summary) ? @object.Key : $"{@object.Key} · {@object.Summary}",
                ObjectIcon.Uri(@object)
            );
        }

        /// <summary>
        /// Returns the query for the active objects, or for the pages among them.
        /// </summary>
        /// <param name="pages">Whether only documents and blog posts are read.</param>
        /// <returns>The query.</returns>
        private static IQuery<ObjectEntity> Active(bool pages)
        {
            var query = new Query<ObjectEntity>().Where(x => x.State == WorkspaceState.Active);

            return pages
                ? query.Where(x => x.Kind == ObjectKind.Document || x.Kind == ObjectKind.Blog)
                : query;
        }

        /// <summary>
        /// Reads the objects of a query, changed last first.
        /// </summary>
        /// <param name="query">The query.</param>
        /// <returns>The objects the author may read; one more than is answered for each that may
        /// be left out beside them.</returns>
        private static IEnumerable<ObjectEntity> Read(IQuery<ObjectEntity> query)
        {
            return CoreHub.ObjectManager.GetObjects(query.OrderByDesc(x => x.Updated).WithPaging(0, MaxChoices + 2));
        }

        /// <summary>
        /// Returns the objects the author opened last. They are read anew, because a visit says
        /// nothing about what the author may read by now.
        /// </summary>
        /// <param name="identityId">The author.</param>
        /// <param name="pages">Whether only documents and blog posts are returned.</param>
        /// <returns>The objects, opened last first.</returns>
        private static IEnumerable<ObjectEntity> Recent(Guid identityId, bool pages)
        {
            if (identityId == Guid.Empty)
            {
                return [];
            }

            var ids = CoreHub.ObjectManager
                .GetRecentObjects(identityId, RecentScan)
                .Where(x => !pages || EditorInclude.IsPage(x))
                .Take(MaxRecent)
                .Select(x => x.Id)
                .ToList();

            return ids.Count == 0
                ? []
                : CoreHub.ObjectManager
                    .GetObjects(new Query<ObjectEntity>().Where(x => ids.Contains(x.Id)))
                    .OrderBy(x => ids.IndexOf(x.Id));
        }

        /// <summary>
        /// Returns the object a search names by its whole key, which leads the matches: many
        /// others may contain the same characters. A former key finds its object, too.
        /// </summary>
        /// <param name="search">The text typed.</param>
        /// <returns>The object, or none.</returns>
        private static IEnumerable<ObjectEntity> Addressed(string search)
        {
            return search.Contains('-') && char.IsAsciiDigit(search[^1]) && CoreHub.ObjectManager.GetObjectByKey(search) is { } @object
                ? [@object]
                : [];
        }

        /// <summary>
        /// Returns the classes the settings select whose objects the author may read, as the
        /// filter of a list does (<see cref="EditorObjectQuery"/>).
        /// </summary>
        /// <param name="query">The settings.</param>
        /// <returns>The classes; none for a workspace the author may not read.</returns>
        private static IEnumerable<Class> ClassesOf(EditorChoiceQuery query)
        {
            var classes = CoreHub.ClassManager
                .GetClasses(new Query<Class>())
                .Where(x => !string.IsNullOrWhiteSpace(x.Name) && ContentVisibility.MayReadObjectsOf(x.Id));

            if (!string.IsNullOrWhiteSpace(query.Workspace))
            {
                var workspaceId = CoreHub.WorkspaceManager.GetWorkspaceByKey(query.Workspace.Trim())?.Id;

                classes = classes.Where(x => x.WorkspaceId == workspaceId);
            }

            var kind = query.Kind?.Trim();

            return string.IsNullOrEmpty(kind) || Same(kind, "any")
                ? classes
                : classes.Where(x => Same(ObjectKind.Normalize(x.Kind), kind));
        }

        /// <summary>
        /// Reads the active fields of many classes and of the classes they inherit from, at once.
        /// </summary>
        /// <param name="classes">The classes.</param>
        /// <returns>The fields.</returns>
        private static IEnumerable<Field> FieldsOf(IEnumerable<Class> classes)
        {
            var ids = new HashSet<Guid>();

            foreach (var @class in classes)
            {
                for (var current = @class; current is not null && ids.Add(current.Id);)
                {
                    current = current.InheritedId is Guid parent ? CoreHub.ClassManager.GetClass(parent) : null;
                }
            }

            return CoreHub.FieldManager
                .GetFields(new Query<Field>())
                .Where(x => ids.Contains(x.ClassId) && !x.Deprecated && x.State == FieldState.Active);
        }

        /// <summary>
        /// Returns the heading of what is archived.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The heading.</returns>
        private static string Archived(IRequest request)
        {
            return I18N.Translate(request, "kleenestar.core:state.archived.label");
        }

        /// <summary>
        /// Returns whether a text contains what is searched.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="search">The search, blank for everything.</param>
        /// <returns><see langword="true"/> when it does.</returns>
        private static bool Contains(string text, string search)
        {
            return string.IsNullOrWhiteSpace(search) || text?.Contains(search.Trim(), StringComparison.CurrentCultureIgnoreCase) == true;
        }

        /// <summary>
        /// Returns whether two names mean the same, as the add-ons compare them.
        /// </summary>
        /// <param name="first">The first name.</param>
        /// <param name="second">The second name.</param>
        /// <returns><see langword="true"/> when they do.</returns>
        private static bool Same(string first, string second)
        {
            return string.Equals(first?.Trim(), second, StringComparison.OrdinalIgnoreCase);
        }
    }
}
