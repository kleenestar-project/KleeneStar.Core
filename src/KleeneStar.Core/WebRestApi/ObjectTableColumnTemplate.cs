using KleeneStar.Core.WebFragment.Profile;
using WebExpress.WebCore.WebMessage;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using WebExpress.WebApp.WebRestApi;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// The cell template of an object overview table column.
    /// </summary>
    /// <remarks>
    /// The cell names the stock renderer of its <see cref="Kind"/> directly, not the
    /// framework's generic <c>inline-edit</c> renderer: that one draws a permanent
    /// "edit" button (with Bootstrap classes the framework no longer ships) and a bare
    /// text input for every kind. The stock renderers mount the smart edit - pencil on
    /// hover, double click, the kind's own editor - and persist through the row's <c>restApi</c> (<c>/api/1/objects?id=…</c>) as a PUT of
    /// <c>{ name: value }</c> themselves (<c>TableTemplates.bindInlineEdit</c>).
    /// </remarks>
    internal sealed class ObjectTableColumnTemplate : IRestApiTableColumnTemplate
    {
        /// <summary>
        /// A person an <see cref="Avatar"/> cell offers, with the portrait it is drawn with.
        /// </summary>
        public sealed class PersonItem : RestApiTableColumnTemplateItem
        {
            /// <summary>
            /// Gets the address of the person's portrait, or <see langword="null"/> when the
            /// initials stand in.
            /// </summary>
            public string Image { get; init; }
        }

        private static readonly JsonSerializerOptions _jsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false
        };

        /// <summary>
        /// Gets the stock renderer identifier, which is the cell's kind.
        /// </summary>
        public string Type => Kind ?? "text";

        /// <summary>
        /// Gets a value indicating whether the cell offers an inline editor.
        /// </summary>
        public bool Editable { get; private init; }

        /// <summary>
        /// Gets the stock renderer the read-only side of the cell is drawn with, one of
        /// <c>text</c>, <c>numeric</c>, <c>date</c>, <c>tag</c>, <c>combo</c> or <c>avatar</c>.
        /// </summary>
        public string Kind { get; private init; }

        /// <summary>
        /// Gets the selectable items of a <c>combo</c> cell, empty for the other kinds.
        /// </summary>
        public IReadOnlyList<RestApiTableColumnTemplateItem> Items { get; private init; } = [];

        /// <summary>
        /// Gets the date format of a <c>date</c> cell.
        /// </summary>
        public string Format { get; private init; } = "yyyy-MM-dd";

        /// <summary>
        /// Gets the address of the object CRUD endpoint an inline edit writes through.
        /// The renderer appends the row's object id to it.
        /// </summary>
        public string Endpoint { get; private set; }

        /// <summary>
        /// Points the template's inline editor at the object CRUD endpoint.
        /// </summary>
        /// <param name="endpoint">The endpoint address.</param>
        public void BindEndpoint(string endpoint)
        {
            Endpoint = endpoint;
        }

        /// <summary>
        /// Returns a read-only cell drawn with the supplied stock renderer.
        /// </summary>
        /// <param name="kind">The stock renderer id.</param>
        /// <returns>The template.</returns>
        public static ObjectTableColumnTemplate ReadOnly(string kind)
        {
            return new ObjectTableColumnTemplate { Kind = kind, Editable = false };
        }

        /// <summary>
        /// Returns an inline-editable cell drawn with the supplied stock renderer.
        /// </summary>
        /// <param name="kind">The stock renderer id.</param>
        /// <returns>The template.</returns>
        public static ObjectTableColumnTemplate Input(string kind)
        {
            return new ObjectTableColumnTemplate { Kind = kind, Editable = true };
        }

        /// <summary>
        /// Returns a cell that shows one of a fixed set of values and, when editable,
        /// offers that set as a drop-down.
        /// </summary>
        /// <param name="items">The selectable items.</param>
        /// <param name="editable">Whether the cell offers the editor.</param>
        /// <returns>The template.</returns>
        public static ObjectTableColumnTemplate Combo(IReadOnlyList<RestApiTableColumnTemplateItem> items, bool editable)
        {
            return new ObjectTableColumnTemplate
            {
                Kind = "combo",
                Editable = editable,
                Items = items ?? []
            };
        }

        /// <summary>
        /// Returns a cell that shows a person as the framework's avatar (the picture or the
        /// initials in a circle, the name beside it) and, when editable, offers the people as a
        /// drop-down. The items are <see cref="PersonItem"/>s, whose image travels along.
        /// </summary>
        /// <param name="items">The people, keyed by the value the cell holds.</param>
        /// <param name="editable">Whether the cell offers the editor.</param>
        /// <returns>The template.</returns>
        public static ObjectTableColumnTemplate Avatar(IReadOnlyList<RestApiTableColumnTemplateItem> items, bool editable)
        {
            return new ObjectTableColumnTemplate
            {
                Kind = "avatar",
                Editable = editable,
                Items = items ?? []
            };
        }

        /// <summary>
        /// Gets the time zone a moment is shown in, or <see langword="null"/> for the browser's.
        /// </summary>
        public string TimeZone { get; private init; }

        /// <summary>
        /// Creates the read-only template of a moment, shown as the reader's profile says.
        /// </summary>
        /// <param name="request">The request, for the reader.</param>
        /// <returns>The template.</returns>
        public static ObjectTableColumnTemplate Moment(IRequest request)
        {
            var (zone, format) = ProfileRegionalFormats.Preferences(request);

            return new ObjectTableColumnTemplate { Kind = "datetime", Editable = false, TimeZone = zone, Format = format };
        }

        /// <summary>
        /// Creates the read-only template of a value shown as a chip.
        /// </summary>
        /// <param name="items">The values with their label and color.</param>
        /// <returns>The template.</returns>
        public static ObjectTableColumnTemplate Chip(IReadOnlyList<RestApiTableColumnTemplateItem> items)
        {
            return new ObjectTableColumnTemplate { Kind = "chip", Editable = false, Items = items ?? [] };
        }

        /// <summary>
        /// Creates a selection editor for fields that allow multiple choices.
        /// </summary>
        /// <param name="items">The selectable items in display order.</param>
        /// <returns>The editable selection template.</returns>
        public static ObjectTableColumnTemplate MultipleSelection(IReadOnlyList<RestApiTableColumnTemplateItem> items)
        {
            return new ObjectTableColumnTemplate { Kind = "selection", Editable = true, Items = items };
        }

        /// <summary>
        /// Serializes the template into the <c>{ type, options }</c> shape the client
        /// template registry consumes. The items travel as an embedded JSON string,
        /// which is the shape the stock combo renderer parses, so the options can be
        /// handed to it unchanged.
        /// </summary>
        /// <returns>The JSON representation.</returns>
        public string ToJson()
        {
            var options = new Dictionary<string, object>
            {
                ["editable"] = Editable,
                ["format"] = Format
            };
            if (Kind == "datetime")
            {
                options["timeZone"] = TimeZone;
            }
            else if (Kind == "chip")
            {
                options["color"] = "secondary";
                options["items"] = JsonSerializer.Serialize(Items.Select(item => new { id = item.Id, label = item.Text, color = item.Color }), _jsonOptions);
            }
            else if (Kind == "selection")
            {
                options["multiselection"] = true;
                options["options"] = JsonSerializer.Serialize(Items.Where(item => !string.IsNullOrEmpty(item.Id))
                    .Select(item => new { id = item.Id, label = item.Text }), _jsonOptions);
            }
            else if (Kind == "avatar")
            {
                options["options"] = JsonSerializer.Serialize(Items
                    .Select(item => new { value = item.Id, text = item.Text, image = (item as PersonItem)?.Image }), _jsonOptions);
            }
            else if (Items.Count > 0)
            {
                var items = Items.Select(item => new { value = item.Id, text = item.Text }).ToArray();
                options["options"] = JsonSerializer.Serialize(items, _jsonOptions);
            }
            return JsonSerializer.Serialize(new { type = Type, options }, _jsonOptions);
        }
    }
}
