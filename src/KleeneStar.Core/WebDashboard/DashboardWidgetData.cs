using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace KleeneStar.Core.WebDashboard
{
    /// <summary>
    /// The content of one widget as the board's endpoint answers it, drawn on the client by the
    /// renderer of its <see cref="Shape"/> (<c>kleenestar.core.dashboard.widget.js</c>).
    /// </summary>
    /// <remarks>
    /// A widget does not draw itself on the server: it answers one of a few shapes - a list of
    /// entries, a figure, a breakdown into bars or a progress made of segments - and the client
    /// draws every widget of a shape alike, in the colours of the theme. Texts are translated
    /// on the server; moments travel as UTC and are formatted in the reader's language by the
    /// client, which knows the reader's clock.
    /// </remarks>
    public sealed class DashboardWidgetData
    {
        /// <summary>
        /// The shape of a list of entries.
        /// </summary>
        public const string ListShape = "list";

        /// <summary>
        /// The shape of a single figure.
        /// </summary>
        public const string NumberShape = "number";

        /// <summary>
        /// The shape of a breakdown into one bar per group.
        /// </summary>
        public const string BarsShape = "bars";

        /// <summary>
        /// The shape of a progress made of segments that add up to a whole.
        /// </summary>
        public const string ProgressShape = "progress";

        /// <summary>
        /// Gets or sets the shape the client draws the content as.
        /// </summary>
        [JsonPropertyName("shape")]
        public string Shape { get; set; }

        /// <summary>
        /// Gets or sets the entries of a list.
        /// </summary>
        [JsonPropertyName("items")]
        public List<DashboardWidgetItem> Items { get; set; }

        /// <summary>
        /// Gets or sets the bars of a breakdown or the segments of a progress.
        /// </summary>
        [JsonPropertyName("segments")]
        public List<DashboardWidgetSegment> Segments { get; set; }

        /// <summary>
        /// Gets or sets the columns of a list drawn as a table, beside the title column;
        /// null for a plain list.
        /// </summary>
        [JsonPropertyName("columns")]
        public List<DashboardWidgetColumn> Columns { get; set; }

        /// <summary>
        /// Gets or sets the figure of a number, already formatted.
        /// </summary>
        [JsonPropertyName("value")]
        public string Value { get; set; }

        /// <summary>
        /// Gets or sets the caption below a figure or above a progress.
        /// </summary>
        [JsonPropertyName("label")]
        public string Label { get; set; }

        /// <summary>
        /// Gets or sets the total a breakdown or a progress is measured against.
        /// </summary>
        [JsonPropertyName("total")]
        public int? Total { get; set; }

        /// <summary>
        /// Gets or sets the text shown in place of content when there is nothing to show.
        /// </summary>
        [JsonPropertyName("empty")]
        public string Empty { get; set; }

        /// <summary>
        /// Gets or sets the reason the widget could not be computed, for example a WQL filter
        /// that does not parse. The client shows it instead of the content.
        /// </summary>
        [JsonPropertyName("error")]
        public string Error { get; set; }

        /// <summary>
        /// Gets or sets the link below the content leading to everything the widget shows a part of.
        /// </summary>
        [JsonPropertyName("more")]
        public DashboardWidgetLink More { get; set; }

        /// <summary>
        /// Gets or sets the page of a list that shows a part of more entries; the client draws
        /// a pager below the list and asks for another page with its offset.
        /// </summary>
        [JsonPropertyName("paging")]
        public DashboardWidgetPaging Paging { get; set; }

        /// <summary>
        /// Creates a list.
        /// </summary>
        /// <param name="items">The entries.</param>
        /// <param name="empty">The text shown when there are none.</param>
        /// <returns>The content.</returns>
        public static DashboardWidgetData List(List<DashboardWidgetItem> items, string empty)
        {
            return new DashboardWidgetData { Shape = ListShape, Items = items ?? [], Empty = empty };
        }

        /// <summary>
        /// Creates a figure.
        /// </summary>
        /// <param name="value">The formatted figure.</param>
        /// <param name="label">The caption below it.</param>
        /// <returns>The content.</returns>
        public static DashboardWidgetData Number(string value, string label)
        {
            return new DashboardWidgetData { Shape = NumberShape, Value = value, Label = label };
        }

        /// <summary>
        /// Creates a breakdown.
        /// </summary>
        /// <param name="segments">One bar per group, largest first.</param>
        /// <param name="total">The number all bars are measured against.</param>
        /// <param name="empty">The text shown when there is nothing to break down.</param>
        /// <returns>The content.</returns>
        public static DashboardWidgetData Bars(List<DashboardWidgetSegment> segments, int total, string empty)
        {
            return new DashboardWidgetData { Shape = BarsShape, Segments = segments ?? [], Total = total, Empty = empty };
        }

        /// <summary>
        /// Creates a progress.
        /// </summary>
        /// <param name="segments">The segments, in the order they are drawn.</param>
        /// <param name="total">The whole the segments add up to.</param>
        /// <param name="label">The caption, for example the share done.</param>
        /// <param name="empty">The text shown when the whole is empty.</param>
        /// <returns>The content.</returns>
        public static DashboardWidgetData Progress(List<DashboardWidgetSegment> segments, int total, string label, string empty)
        {
            return new DashboardWidgetData { Shape = ProgressShape, Segments = segments ?? [], Total = total, Label = label, Empty = empty };
        }

        /// <summary>
        /// Creates the answer of a widget that could not be computed.
        /// </summary>
        /// <param name="error">The reason, translated.</param>
        /// <returns>The content.</returns>
        public static DashboardWidgetData Failure(string error)
        {
            return new DashboardWidgetData { Error = error };
        }
    }

    /// <summary>
    /// One entry of a list widget.
    /// </summary>
    public sealed class DashboardWidgetItem
    {
        /// <summary>
        /// Gets or sets the title of the entry.
        /// </summary>
        [JsonPropertyName("title")]
        public string Title { get; set; }

        /// <summary>
        /// Gets or sets the address the entry leads to.
        /// </summary>
        [JsonPropertyName("uri")]
        public string Uri { get; set; }

        /// <summary>
        /// Gets or sets the address of the icon in front of the entry.
        /// </summary>
        [JsonPropertyName("icon")]
        public string Icon { get; set; }

        /// <summary>
        /// Gets or sets the small line below the title, for example the key and the workspace.
        /// </summary>
        [JsonPropertyName("meta")]
        public string Meta { get; set; }

        /// <summary>
        /// Gets or sets a longer plain text below the title, for example the opening of a post.
        /// </summary>
        [JsonPropertyName("teaser")]
        public string Teaser { get; set; }

        /// <summary>
        /// Gets or sets the moment the entry is about, in UTC, which the client appends to the
        /// meta line in the reader's language.
        /// </summary>
        [JsonPropertyName("date")]
        public DateTime? Date { get; set; }

        /// <summary>
        /// Gets or sets how the client writes <see cref="Date"/>: <c>relative</c> (three days
        /// ago), <c>datetime</c>, or <c>date</c> for a moment without a time of day.
        /// </summary>
        [JsonPropertyName("dateStyle")]
        public string DateStyle { get; set; }

        /// <summary>
        /// Gets or sets the chip at the end of the entry, for example the state of an object.
        /// </summary>
        [JsonPropertyName("badge")]
        public string Badge { get; set; }

        /// <summary>
        /// Gets or sets the tone of the chip: <c>secondary</c>, <c>primary</c>, <c>success</c>,
        /// <c>warning</c>, <c>danger</c> or <c>info</c>.
        /// </summary>
        [JsonPropertyName("tone")]
        public string Tone { get; set; }

        /// <summary>
        /// Gets or sets the cells of a table row, in the order of the columns.
        /// </summary>
        [JsonPropertyName("cells")]
        public List<DashboardWidgetCell> Cells { get; set; }

        /// <summary>
        /// Gets or sets how deep the entry stands in the hierarchy, 0 for a root.
        /// </summary>
        [JsonPropertyName("depth")]
        public int Depth { get; set; }

        /// <summary>
        /// Gets or sets whether the entry only stands for its children - a parent the filter
        /// did not select, or one listed on another page.
        /// </summary>
        [JsonPropertyName("context")]
        public bool Context { get; set; }
    }

    /// <summary>
    /// One bar of a breakdown or one segment of a progress.
    /// </summary>
    public sealed class DashboardWidgetSegment
    {
        /// <summary>
        /// Gets or sets the name of the group.
        /// </summary>
        [JsonPropertyName("label")]
        public string Label { get; set; }

        /// <summary>
        /// Gets or sets the number of the group.
        /// </summary>
        [JsonPropertyName("value")]
        public int Value { get; set; }

        /// <summary>
        /// Gets or sets the tone the bar is drawn in; without one the client takes the next
        /// colour of its palette.
        /// </summary>
        [JsonPropertyName("tone")]
        public string Tone { get; set; }
    }

    /// <summary>
    /// The page a list widget shows of all its entries.
    /// </summary>
    public sealed class DashboardWidgetPaging
    {
        /// <summary>
        /// Gets or sets the position of the first entry shown, counted from 0.
        /// </summary>
        [JsonPropertyName("offset")]
        public int Offset { get; set; }

        /// <summary>
        /// Gets or sets the number of entries a page holds.
        /// </summary>
        [JsonPropertyName("limit")]
        public int Limit { get; set; }

        /// <summary>
        /// Gets or sets the number of all entries.
        /// </summary>
        [JsonPropertyName("total")]
        public int Total { get; set; }

        /// <summary>
        /// Returns the page a list shows, or <see langword="null"/> when one page holds everything.
        /// </summary>
        /// <param name="offset">The position of the first entry shown.</param>
        /// <param name="limit">The number of entries a page holds.</param>
        /// <param name="total">The number of all entries.</param>
        /// <returns>The page, or <see langword="null"/>.</returns>
        public static DashboardWidgetPaging Of(int offset, int limit, int total)
        {
            return total > limit ? new DashboardWidgetPaging { Offset = offset, Limit = limit, Total = total } : null;
        }
    }

    /// <summary>
    /// A link below the content of a widget.
    /// </summary>
    public sealed class DashboardWidgetLink
    {
        /// <summary>
        /// Gets or sets the text of the link, translated.
        /// </summary>
        [JsonPropertyName("text")]
        public string Text { get; set; }

        /// <summary>
        /// Gets or sets the address of the link.
        /// </summary>
        [JsonPropertyName("uri")]
        public string Uri { get; set; }
    }

    /// <summary>
    /// A column of a list drawn as a table.
    /// </summary>
    public sealed class DashboardWidgetColumn
    {
        /// <summary>
        /// Gets or sets the key of the column.
        /// </summary>
        [JsonPropertyName("key")]
        public string Key { get; set; }

        /// <summary>
        /// Gets or sets the translated heading.
        /// </summary>
        [JsonPropertyName("label")]
        public string Label { get; set; }
    }

    /// <summary>
    /// A cell of a table row: a text, a moment or a chip.
    /// </summary>
    public sealed class DashboardWidgetCell
    {
        /// <summary>
        /// Gets or sets the text of the cell.
        /// </summary>
        [JsonPropertyName("text")]
        public string Text { get; set; }

        /// <summary>
        /// Gets or sets the moment shown instead of a text, in UTC.
        /// </summary>
        [JsonPropertyName("date")]
        public DateTime? Date { get; set; }

        /// <summary>
        /// Gets or sets the tone; a cell that names one is drawn as a chip.
        /// </summary>
        [JsonPropertyName("tone")]
        public string Tone { get; set; }
    }
}
