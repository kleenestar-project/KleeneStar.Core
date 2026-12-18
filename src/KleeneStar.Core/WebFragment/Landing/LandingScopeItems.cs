using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebFragment.Object;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WebFragment.Landing
{
    /// <summary>
    /// Turns one page of an entry-path slice into the items of the page's data list: each drawn
    /// by the client template <c>kleenestar-landing-row</c> (<c>kleenestar.core.landing.row.js</c>)
    /// from the values it carries - title and route, a one-line teaser, the meta line, a badge and
    /// the state - and grouped by kind under items drawn by <c>kleenestar-landing-caption</c>.
    /// </summary>
    /// <remarks>
    /// A bare key and summary told the reader what an object is called but not whether it needs
    /// them; a row names where it lives, why it is on the list, who changed it last and whether it
    /// is still open. The template draws the shape of the landing page's rows
    /// (<see cref="LandingRow"/>), so the start page and the entry-path pages read alike.
    /// <para>
    /// The slices other than "mine" mix kinds, so the rows of a page are grouped by kind in the
    /// order of the kinds (documents before issues before assets), each under a caption with its
    /// count; a page of one kind shows no caption. Within a group the newest change leads. A
    /// finished object (state in the <c>done</c> category) keeps its place but is drawn quieter.
    /// </para>
    /// </remarks>
    internal static class LandingScopeItems
    {
        /// <summary>
        /// The client template of a row.
        /// </summary>
        public const string RowTemplate = "kleenestar-landing-row";

        /// <summary>
        /// The client template of a caption dividing the kinds.
        /// </summary>
        public const string CaptionTemplate = "kleenestar-landing-caption";

        /// <summary>
        /// The longest teaser taken from a description; the row clips it to one line anyway.
        /// </summary>
        private const int TeaserLength = 240;

        /// <summary>
        /// Builds the items of one page.
        /// </summary>
        /// <param name="slice">The slice the page belongs to.</param>
        /// <param name="identityId">The calling identity.</param>
        /// <param name="entries">The objects of the page, newest change first.</param>
        /// <param name="request">The request, for translating and routes.</param>
        /// <returns>The items: captions and rows.</returns>
        public static IEnumerable<RestApiListItem> Build
        (
            LandingSlice slice,
            Guid identityId,
            IReadOnlyList<Model.Entities.Object> entries,
            IRequest request
        )
        {
            if (entries.Count == 0)
            {
                return [];
            }

            var notes = slice.Annotate(entries, identityId, request) ?? new Dictionary<Guid, LandingScopeNote>();
            var states = ResolveStates(entries);
            var items = new List<RestApiListItem>();
            var groups = entries
                .GroupBy(x => x.Kind ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                .Select(x => (Kind: CoreHub.ObjectKindManager.GetKind(x.Key), Entries: x.ToList()))
                .OrderBy(x => x.Kind?.Order ?? int.MaxValue)
                .ToList();

            foreach (var group in groups)
            {
                if (groups.Count > 1)
                {
                    var label = group.Kind is null
                        ? I18N.Translate(request, "kleenestar.core:landing.scope.other")
                        : I18N.Translate(request, group.Kind.Label);
                    var text = LandingHtml.Join(label, group.Entries.Count.ToString("N0", request?.Culture));

                    items.Add(new RestApiListItem
                    {
                        Id = "caption:" + (group.Kind?.Key ?? "other"),
                        Text = text,
                        Type = CaptionTemplate,
                        RendererOptions = new Dictionary<string, object> { ["text"] = text }
                    });
                }

                foreach (var entry in group.Entries)
                {
                    states.TryGetValue(entry.Id, out var category);
                    notes.TryGetValue(entry.Id, out var note);

                    items.Add(BuildRow(entry, group.Kind, category, note, request));
                }
            }

            return items;
        }

        /// <summary>
        /// Builds the item of a single object.
        /// </summary>
        /// <remarks>
        /// The summary is the link because it is what a reader scans for; the key leads the
        /// meta line because it is what the object is called elsewhere - in a commit, in a
        /// notification, in a conversation. The last change names who made it, since "changed
        /// an hour ago" matters most when it was somebody else.
        /// </remarks>
        private static RestApiListItem BuildRow
        (
            Model.Entities.Object entry,
            IObjectKind kind,
            StatusCategory category,
            LandingScopeNote note,
            IRequest request
        )
        {
            var workspace = CoreHub.WorkspaceManager?.GetWorkspace(entry.WorkspaceId)?.Name;
            var title = string.IsNullOrWhiteSpace(entry.Summary) ? entry.Key : entry.Summary;
            var image = ObjectIcon.Uri(entry);
            var values = new Dictionary<string, object>
            {
                ["title"] = title,
                ["uri"] = CoreHub.ObjectKindManager.ResolveDetailUri(entry)?.ToString(),
                ["image"] = image,
                ["icon"] = image is null ? (ObjectIcon.Resolve(entry, kind?.Icon ?? new IconObject()) as Icon)?.Class : null,
                ["teaser"] = Teaser(entry.Description),
                ["meta"] = LandingHtml.Join(entry.Key, workspace, note?.Meta, DescribeChange(entry, request)),
                ["done"] = IsDone(category)
            };

            if (!string.IsNullOrWhiteSpace(note?.Badge))
            {
                values["badge"] = I18N.Translate(request, note.Badge);
                values["badgeTone"] = note.Tone ?? "primary";
            }

            if (category is not null)
            {
                values["state"] = ObjectBoardProjection.CategoryLabel(category);
                values["stateTone"] = (ObjectBoardProjection.CategoryColorCss(category) ?? "wx-color-secondary").Replace("wx-color-", string.Empty);
            }

            return new RestApiListItem
            {
                Id = entry.Id.ToString(),
                Text = title,
                Type = RowTemplate,
                RendererOptions = values
            };
        }

        /// <summary>
        /// Returns "changed 2 hours ago by Jane Doe", or without the name when the change
        /// was the system's or the account is gone.
        /// </summary>
        private static string DescribeChange(Model.Entities.Object entry, IRequest request)
        {
            var age = LandingHtml.Age(entry.Updated, request);
            var who = entry.UpdaterId is Guid id && id != Guid.Empty
                ? CoreHub.IdentityManager?.GetIdentity(id)?.Name
                : null;

            return string.IsNullOrWhiteSpace(who)
                ? I18N.Translate(request, "kleenestar.core:landing.scope.meta.changed", age)
                : I18N.Translate(request, "kleenestar.core:landing.scope.meta.changedby", age, who);
        }

        /// <summary>
        /// Returns the first words of a description as a one-line teaser, or <see langword="null"/>
        /// when there is none or the description is a workbook (whose plain text is a grid of
        /// cells, not a sentence).
        /// </summary>
        private static string Teaser(string description)
        {
            if (string.IsNullOrWhiteSpace(description)
                || ProseText.IsEmpty(description)
                || WorkbookText.IsWorkbook(description))
            {
                return null;
            }

            var text = string.Join(" ", (ProseText.ToPlainText(description) ?? string.Empty)
                .Split((char[])null, StringSplitOptions.RemoveEmptyEntries));

            if (text.Length == 0)
            {
                return null;
            }

            return text.Length <= TeaserLength ? text : text[..TeaserLength] + "…";
        }

        /// <summary>
        /// Resolves the status category of every row, reading each class's workflow once.
        /// </summary>
        /// <returns>The categories by object id; objects of a class without workflow map to <see langword="null"/>.</returns>
        private static Dictionary<Guid, StatusCategory> ResolveStates(IReadOnlyList<Model.Entities.Object> entries)
        {
            var result = new Dictionary<Guid, StatusCategory>();
            var contexts = new Dictionary<Guid, ObjectBoardClassContext>();
            var categories = CoreHub.StatusManager
                .GetStatusCategories(new Query<StatusCategory>())
                .ToDictionary(x => x.Id);

            foreach (var entry in entries)
            {
                if (!contexts.TryGetValue(entry.ClassId, out var context))
                {
                    var @class = CoreHub.ClassManager.GetClass(entry.ClassId);
                    context = @class is null ? null : ObjectBoardProjection.BuildClassContext(@class);
                    contexts[entry.ClassId] = context;
                }

                result[entry.Id] = context is null
                    ? null
                    : ObjectBoardProjection.ResolveCategory(entry.Id, context, categories);
            }

            return result;
        }

        /// <summary>
        /// Tells whether a status category is the finished one.
        /// </summary>
        private static bool IsDone(StatusCategory category)
        {
            return category is not null && ObjectBoardProjection.Normalize(category.Name) == "done";
        }
    }
}
