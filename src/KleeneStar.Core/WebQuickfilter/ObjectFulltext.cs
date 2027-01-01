using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebPermission;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebIndex.Queries;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebQuickfilter
{
    /// <summary>
    /// Finds the objects that contain a text in their key, title, description or one of the fields
    /// of their class, inherited ones included (<c>kleenestar.search.md</c>).
    /// </summary>
    /// <remarks>
    /// The text is searched as it is, anywhere in a value and without regard to case. A value is
    /// compared as the reader sees it, not as it is stored: an editor document and a workbook as
    /// their words, a reference as the titles of its targets, a state as its name. The store cannot
    /// tell these forms, so the texts are read and compared here.
    /// <para>
    /// Everything is read the way the reader may read it: objects and the targets of references
    /// through the object manager, fields of a class only where its field values may be read
    /// (<see cref="ContentVisibility.ClassesWithoutFieldValues"/>). A password is never compared,
    /// since a hit would tell it letter by letter.
    /// </para>
    /// </remarks>
    public static class ObjectFulltext
    {
        /// <summary>
        /// Finds the objects that contain a text.
        /// </summary>
        /// <param name="text">The text, not blank.</param>
        /// <returns>The ids of the objects, and of those among them that contain the text in
        /// their key or title.</returns>
        public static (IReadOnlySet<Guid> Ids, IReadOnlySet<Guid> Prominent) Find(string text)
        {
            var wanted = text.Trim();
            var ids = new HashSet<Guid>();
            var prominent = new HashSet<Guid>();
            var others = new Dictionary<Guid, Guid>();

            foreach (var item in CoreHub.ObjectManager.GetTexts(new Query<ObjectEntity>()))
            {
                if (Contains(item.Key, wanted) || Contains(item.Summary, wanted))
                {
                    prominent.Add(item.Id);
                    ids.Add(item.Id);
                }
                else if (Contains(TextOf(item.Description), wanted))
                {
                    ids.Add(item.Id);
                }
                else
                {
                    others[item.Id] = item.ClassId;
                }
            }

            ids.UnionWith(FindInFields(others, wanted));

            return (ids, prominent);
        }

        /// <summary>
        /// Returns whether the values of a field are searched. A password must not be found, and a
        /// file, a picture and a truth value carry no text.
        /// </summary>
        /// <param name="field">The field.</param>
        /// <returns>True if they are.</returns>
        public static bool IsSearched(Field field)
        {
            return field is not null && !field.Deprecated && field.State == FieldState.Active
                && field.FieldType is not (FieldType.Password or FieldType.Attachment or FieldType.Avatar or FieldType.Boolean);
        }

        /// <summary>
        /// Finds the objects that contain a text in a field.
        /// </summary>
        /// <param name="objects">The objects looked at, with their classes.</param>
        /// <param name="wanted">The text.</param>
        /// <returns>The ids of the objects.</returns>
        private static HashSet<Guid> FindInFields(IReadOnlyDictionary<Guid, Guid> objects, string wanted)
        {
            var refused = ContentVisibility.ClassesWithoutFieldValues();

            var rows = new List<(Guid ObjectId, string Data, Field Field)>();

            // what an object has a value for depends on its class: a value left behind by a class
            // it once had, and a private field of a base class, are not shown and not found. Read
            // class by class, a statement names the fields of one class only, and no object is
            // looked up with the fields of all the others
            foreach (var members in objects.GroupBy(x => x.Value, x => x.Key).Where(x => !refused.Contains(x.Key)))
            {
                var fields = ClassFields.Active(members.Key).Where(IsSearched).ToDictionary(x => x.Id);

                rows.AddRange(CoreHub.ValueManager
                    .GetData(members, fields.Keys)
                    .Where(x => !string.IsNullOrEmpty(x.Value))
                    .Select(x => (x.Key.ObjectId, x.Value, fields[x.Key.FieldId])));
            }

            var titles = ObjectFieldAttributes.Summaries(rows
                .Where(x => IsReference(x.Field))
                .SelectMany(x => ObjectFieldAttributes.ReferencedIds(x.Data) ?? []));
            var workflows = new Dictionary<Guid, Workflow>();
            var accounts = new Lazy<Dictionary<Guid, string>>(() => CoreHub.IdentityManager.GetIdentities(new Query<Identity>()).ToDictionary(x => x.Id, x => x.Name));

            return [.. rows
                .GroupBy(x => x.ObjectId)
                .Where(x => x.Any(row => Texts(row.Field, row.Data).Any(value => Contains(value, wanted))))
                .Select(x => x.Key)];

            IEnumerable<string> Texts(Field field, string data)
            {
                switch (field.FieldType)
                {
                    case FieldType.Reference:
                    case FieldType.CascadingReference:
                        // a target the reader may not read has no title here
                        return ObjectFieldAttributes.ReferencedIds(data) is { } targets
                            ? targets.Where(titles.ContainsKey).Select(x => titles[x])
                            : [TextOf(data)];

                    case FieldType.Cascading:
                        return FieldOptionHierarchy.ResolvePath(field, data);

                    case FieldType.Workflow:
                        return [StatusOf(field, data)];

                    // the forms store the name, an import may have stored the account
                    case FieldType.User when Guid.TryParse(data, out var accountId):
                        return [accounts.Value.GetValueOrDefault(accountId)];

                    default:
                        return [TextOf(data)];
                }
            }

            string StatusOf(Field field, string data)
            {
                if (field.WorkflowId is not Guid workflowId)
                {
                    return data;
                }

                if (!workflows.TryGetValue(workflowId, out var workflow))
                {
                    workflows[workflowId] = workflow = CoreHub.WorkflowManager.GetWorkflowWithStructure(workflowId);
                }

                return CoreHub.WorkflowManager.ResolveStatus(workflow, data)?.Name ?? data;
            }
        }

        /// <summary>
        /// Returns whether the values of a field name objects.
        /// </summary>
        /// <param name="field">The field.</param>
        /// <returns>True for a reference.</returns>
        private static bool IsReference(Field field)
        {
            return field.FieldType is FieldType.Reference or FieldType.CascadingReference;
        }

        /// <summary>
        /// Returns the words of a stored text. A workbook is read whole, while the previews stop
        /// after its first cells.
        /// </summary>
        /// <param name="value">The stored text.</param>
        /// <returns>The words, or null.</returns>
        private static string TextOf(string value)
        {
            return WorkbookText.Read(value) is { } workbook ? workbook.ToPlainText() : ProseText.ToPlainText(value);
        }

        /// <summary>
        /// Returns whether a value contains the text, without regard to case.
        /// </summary>
        /// <param name="value">The value, or null.</param>
        /// <param name="wanted">The text.</param>
        /// <returns>True if it does.</returns>
        private static bool Contains(string value, string wanted)
        {
            return value?.Contains(wanted, StringComparison.OrdinalIgnoreCase) == true;
        }
    }
}
