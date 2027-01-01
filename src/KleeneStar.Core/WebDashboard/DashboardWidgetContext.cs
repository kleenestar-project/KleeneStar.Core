using KleeneStar.Core.WebInsight;
using KleeneStar.Core.WebPermission;
using KleeneStar.Core.WebQuickfilter;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;
using WebExpress.WebIndex.Wql;
using ObjectEntity = KleeneStar.Model.Entities.Object;
using AssetQuickfilter = KleeneStar.Core.WWW.Api._1_.Assets._workspacekey_.KanbanQuickfilter;
using IssueQuickfilter = KleeneStar.Core.WWW.Api._1_.Objects._workspacekey_.KanbanQuickfilter;

namespace KleeneStar.Core.WebDashboard
{
    /// <summary>
    /// The board a widget is computed for, the reader it is computed for and the widget's own
    /// settings.
    /// </summary>
    /// <remarks>
    /// A board stands for a place: the dashboard tab of an overview stands for one workspace
    /// and one kind of object, the dashboard tab of an insight for the objects the insight
    /// selects in every workspace the reader may read. A widget never reaches past that place;
    /// <see cref="Objects"/> narrows every object query to it, and a widget reading something
    /// else - polls, appointments - reads it in <see cref="Workspaces"/>. The reads go through
    /// the managers, so the reader's permissions and security levels apply as everywhere.
    /// </remarks>
    public sealed class DashboardWidgetContext
    {
        private string Search { get; init; }
        private string SearchWql { get; init; }
        private IReadOnlyList<string> Filters { get; init; } = [];

        /// <summary>
        /// Gets the request the widget is computed in.
        /// </summary>
        public IRequest Request { get; init; }

        /// <summary>
        /// Gets the account reading the board, or <see cref="Guid.Empty"/> for nobody.
        /// </summary>
        public Guid IdentityId { get; init; }

        /// <summary>
        /// Gets the active workspaces the board stands for that the reader may read.
        /// </summary>
        public IReadOnlyList<Workspace> Workspaces { get; init; } = [];

        /// <summary>
        /// Gets the kind of object the board stands for, or <see langword="null"/> for every kind.
        /// </summary>
        public string Kind { get; init; }

        /// <summary>
        /// Gets the insight the board belongs to, or <see langword="null"/> for the board of an
        /// overview.
        /// </summary>
        public Insight Insight { get; init; }

        /// <summary>
        /// Gets the settings of the widget, keyed by setting name without case.
        /// </summary>
        public IReadOnlyDictionary<string, string> Settings { get; init; } = new Dictionary<string, string>();

        /// <summary>
        /// Gets the position of the first entry a list widget is asked for, counted from 0; the
        /// client's pager sets it, it is no setting of the widget.
        /// </summary>
        public int Offset { get; init; }

        /// <summary>
        /// Gets the moment the widget is computed at, in UTC.
        /// </summary>
        public DateTime Now { get; init; } = DateTime.UtcNow;

        /// <summary>
        /// Gets the function answering the address of an object's page; by default the detail
        /// page of its kind.
        /// </summary>
        public Func<ObjectEntity, string> Link { get; init; } = x => CoreHub.ObjectKindManager.ResolveDetailUri(x)?.ToString();

        /// <summary>
        /// Gets the culture figures are written in.
        /// </summary>
        public CultureInfo Culture => Request?.Culture ?? CultureInfo.CurrentCulture;

        /// <summary>
        /// Gets whether the board spans more than one workspace, so an entry has to say which
        /// one it comes from.
        /// </summary>
        public bool SpansWorkspaces => Insight is not null || Workspaces.Count > 1;

        /// <summary>
        /// Creates the context of the dashboard tab of an overview.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <param name="workspace">The workspace of the overview.</param>
        /// <param name="kind">The kind of object the overview shows.</param>
        /// <param name="settings">The settings of the widget.</param>
        /// <returns>The context.</returns>
        public static DashboardWidgetContext ForWorkspace(IRequest request, Workspace workspace, string kind, IReadOnlyDictionary<string, string> settings)
        {
            var readable = workspace is not null
                && workspace.State == WorkspaceState.Active
                && ContentVisibility.MayRead(workspace.Id);

            return new DashboardWidgetContext
            {
                Request = request,
                IdentityId = CoreHub.SessionManager?.GetCurrentIdentityId(request) ?? Guid.Empty,
                Workspaces = readable ? [workspace] : [],
                Kind = kind,
                Settings = Normalize(settings)
            };
        }

        /// <summary>
        /// Creates the context of the dashboard tab of an insight.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <param name="insight">The insight.</param>
        /// <param name="settings">The settings of the widget.</param>
        /// <returns>The context.</returns>
        public static DashboardWidgetContext ForInsight(IRequest request, Insight insight, IReadOnlyDictionary<string, string> settings)
        {
            var workspaces = insight is null
                ? []
                : CoreHub.WorkspaceManager
                    .GetWorkspaces(ContentVisibility.Restrict(new Query<Workspace>()))
                    .Where(x => x.State == WorkspaceState.Active)
                    .OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
                    .ToList();

            return new DashboardWidgetContext
            {
                Request = request,
                IdentityId = CoreHub.SessionManager?.GetCurrentIdentityId(request) ?? Guid.Empty,
                Workspaces = workspaces,
                Insight = insight,
                Settings = Normalize(settings)
            };
        }

        /// <summary>
        /// Reads a text setting.
        /// </summary>
        /// <param name="key">The name of the setting.</param>
        /// <returns>The trimmed text, or <see langword="null"/> when it is blank or missing.</returns>
        public string Text(string key)
        {
            return Settings.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value.Trim() : null;
        }

        /// <summary>
        /// Reads a number setting, kept within its bounds.
        /// </summary>
        /// <param name="key">The name of the setting.</param>
        /// <param name="fallback">The number when the setting is blank or no number.</param>
        /// <param name="min">The smallest number allowed.</param>
        /// <param name="max">The largest number allowed.</param>
        /// <returns>The number.</returns>
        public int Number(string key, int fallback, int min, int max)
        {
            var value = int.TryParse(Text(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : fallback;

            return Math.Clamp(value, min, max);
        }

        /// <summary>
        /// Reads a check box setting.
        /// </summary>
        /// <param name="key">The name of the setting.</param>
        /// <param name="fallback">The answer when the setting is missing.</param>
        /// <returns>Whether the box is ticked.</returns>
        public bool Flag(string key, bool fallback = false)
        {
            var text = Text(key);

            return text is null ? fallback : text is "true" or "1" or "on" or "yes";
        }

        /// <summary>
        /// Translates a text into the reader's language.
        /// </summary>
        /// <param name="key">The internationalization key.</param>
        /// <param name="args">The values the text is formatted with.</param>
        /// <returns>The text.</returns>
        public string Translate(string key, params object[] args)
        {
            return I18N.Translate(Request, key, args);
        }

        /// <summary>
        /// Returns a copy of the context asking for the page at another offset.
        /// </summary>
        /// <param name="offset">The first entry of the page, counted from 0.</param>
        /// <returns>The copy.</returns>
        public DashboardWidgetContext WithOffset(int offset)
        {
            return WithQuery(offset, Search, SearchWql, Filters);
        }

        /// <summary>
        /// Returns a copy of the context with the dashboard's current query and the requested page.
        /// </summary>
        /// <param name="offset">The first entry of the page, counted from zero.</param>
        /// <param name="search">The plain search term.</param>
        /// <param name="wql">The advanced search expression.</param>
        /// <param name="filters">The selected quickfilter identifiers.</param>
        /// <returns>The context for the requested query and page.</returns>
        public DashboardWidgetContext WithQuery(int offset, string search, string wql, IReadOnlyList<string> filters)
        {
            return new DashboardWidgetContext
            {
                Request = Request,
                IdentityId = IdentityId,
                Workspaces = Workspaces,
                Kind = Kind,
                Insight = Insight,
                Settings = Settings,
                Now = Now,
                Link = Link,
                Offset = Math.Max(0, offset),
                Search = search?.Trim(),
                SearchWql = wql?.Trim(),
                Filters = filters ?? []
            };
        }

        /// <summary>
        /// Returns the offset of the page to show: the one asked for, moved back to the last page
        /// when the list has shrunk since, and always the start of a page.
        /// </summary>
        /// <param name="limit">The number of entries a page holds.</param>
        /// <param name="total">The number of all entries.</param>
        /// <returns>The offset.</returns>
        public int PageOffset(int limit, int total)
        {
            if (limit <= 0 || total <= limit)
            {
                return 0;
            }

            var last = (total - 1) / limit * limit;

            return Math.Min(Math.Max(0, Offset) / limit * limit, last);
        }

        /// <summary>
        /// Writes a figure in the reader's culture.
        /// </summary>
        /// <param name="value">The figure.</param>
        /// <returns>The text.</returns>
        public string Format(int value)
        {
            return value.ToString("N0", Culture);
        }

        /// <summary>
        /// Builds the query of the objects the board stands for, narrowed by a WQL expression.
        /// </summary>
        /// <param name="wql">
        /// The expression, for example <c>Summary ~ "printer" order by Updated desc</c>; blank for
        /// every object of the board.
        /// </param>
        /// <param name="error">The reason, translated, when the expression is not valid.</param>
        /// <param name="defaultOrder">
        /// The order of the objects, newest first by this key, when the expression names none and
        /// searches no text: matches of a text stand by relevance.
        /// </param>
        /// <returns>The query, or <see langword="null"/> when the expression is not valid.</returns>
        /// <remarks>
        /// Archived objects are left out, and so is everything outside the board's workspaces,
        /// its kind and its insight. The query is read through <c>ObjectManager</c>, which adds
        /// the reader's permissions and security levels.
        /// </remarks>
        public IQuery<ObjectEntity> Objects(string wql, out string error, Expression<Func<ObjectEntity, object>> defaultOrder = null)
        {
            error = null;

            IQuery<ObjectEntity> query = new Query<ObjectEntity>();
            var ordered = false;

            if (!string.IsNullOrWhiteSpace(wql))
            {
                var parsed = Parse(wql, out error);

                if (parsed is null)
                {
                    return null;
                }

                query = parsed;
                ordered = parsed.OrderBys.Count > 0;
            }

            var workspaceIds = Workspaces.Select(x => x.Id).ToList();

            query = query
                .Where(x => workspaceIds.Contains(x.WorkspaceId))
                .Where(x => x.State == WorkspaceState.Active);

            if (!string.IsNullOrWhiteSpace(Kind))
            {
                var kind = Kind;

                query = query.Where(x => x.Kind == kind);
            }

            if (Insight is not null)
            {
                query = InsightScope.Apply(Insight, query);
            }

            if (!ordered && defaultOrder is not null)
            {
                query = query.OrderByDesc(defaultOrder);
            }

            return ApplyDashboardQuery(query, true, out error);
        }

        /// <summary>
        /// Builds the query of the objects of one kind in the board's workspaces, whatever kind
        /// and insight the board stands for - the posts a news widget shows on the board of the
        /// issues, say.
        /// </summary>
        /// <param name="kind">The kind of object.</param>
        /// <returns>The query of the active objects of the kind, newest first.</returns>
        public IQuery<ObjectEntity> ObjectsOfKind(string kind)
        {
            var workspaceIds = Workspaces.Select(x => x.Id).ToList();

            return new Query<ObjectEntity>()
                .Where(x => workspaceIds.Contains(x.WorkspaceId))
                .Where(x => x.State == WorkspaceState.Active)
                .Where(x => x.Kind == kind)
                .OrderByDesc(x => x.Created);
        }

        /// <summary>
        /// Builds the query of another kind in the board's workspaces, narrowed by the dashboard
        /// search.
        /// </summary>
        /// <param name="kind">The kind of object.</param>
        /// <param name="error">The translated reason when the advanced search is invalid.</param>
        /// <returns>The query, or <see langword="null"/> when the advanced search is invalid.</returns>
        /// <remarks>
        /// The quickfilters of the board apply only when the kind is the board's own: its chips
        /// and the filters defined for its view speak of that kind (an assignee, the fields of
        /// its classes), and would leave the posts a news widget reads on the board of the
        /// issues empty as soon as one is active.
        /// </remarks>
        public IQuery<ObjectEntity> ObjectsOfKind(string kind, out string error)
        {
            var own = Insight is null && string.Equals(kind, Kind, StringComparison.OrdinalIgnoreCase);

            return ApplyDashboardQuery(ObjectsOfKind(kind), own, out error);
        }

        /// <summary>
        /// Narrows a widget query by the dashboard search and, when asked, by the selected
        /// quickfilters.
        /// </summary>
        /// <param name="query">The query scoped to the widget and the board.</param>
        /// <param name="quickfilters">Whether the quickfilters of the board apply.</param>
        /// <param name="error">The translated reason when the advanced search is invalid.</param>
        /// <returns>The narrowed query, or <see langword="null"/> when the advanced search is invalid.</returns>
        /// <remarks>
        /// Only the filter of the search counts: an <c>order by</c> in it is left out, since the
        /// widget decides the order of what it shows.
        /// </remarks>
        private IQuery<ObjectEntity> ApplyDashboardQuery(IQuery<ObjectEntity> query, bool quickfilters, out string error)
        {
            error = null;

            if (!string.IsNullOrWhiteSpace(SearchWql))
            {
                var search = Parse(SearchWql, out error);

                if (search is null)
                {
                    return null;
                }

                query = query.And(search);
            }
            else if (!string.IsNullOrWhiteSpace(Search))
            {
                query = query.Where(ObjectKindBoardFilter.Matches(Search));
            }

            // the active scope is the board's own; a stored archived chip cannot widen it
            var filters = quickfilters
                ? Filters.Where(x => !string.Equals(x, ObjectKindQuickfilter.ArchivedId, StringComparison.OrdinalIgnoreCase)).ToList()
                : [];

            if (filters.Count == 0)
            {
                return query;
            }

            var viewKey = Insight is not null ? InsightScope.QuickfilterView : Kind switch
            {
                ObjectKind.Issue => IssueQuickfilter.ViewKey,
                ObjectKind.Asset => AssetQuickfilter.ViewKey,
                _ => null
            };

            return ObjectKindQuickfilter.Apply(query, filters, Request, viewKey);
        }

        /// <summary>
        /// Parses a WQL expression of a widget or of the dashboard search into a query.
        /// </summary>
        /// <param name="wql">The expression, not blank.</param>
        /// <param name="error">The reason, translated, when the expression is not valid.</param>
        /// <returns>The query, or <see langword="null"/> when the expression is not valid.</returns>
        private IQuery<ObjectEntity> Parse(string wql, out string error)
        {
            error = null;

            try
            {
                var statement = WqlWithin.CreateParser<ObjectEntity>().Parse(wql);

                if (statement is null || statement.HasErrors)
                {
                    // the parser names its reason by an internationalization key
                    var reason = statement?.Error?.Message;
                    var text = string.IsNullOrWhiteSpace(reason) ? wql : Translate(reason, [.. statement.Error.Arguments]);
                    var position = statement?.Error is { } failure && failure.Position >= 0 && failure.Position < wql.Length
                        ? wql.Substring(failure.Position, Math.Clamp(failure.Length, 1, wql.Length - failure.Position))
                        : null;

                    error = Translate("kleenestar.core:dashboard.widget.wql.invalid", string.IsNullOrWhiteSpace(position) ? text : $"{text} ({position})");

                    return null;
                }

                return statement.ToQuery(WqlQueryMode.Translatable);
            }
            catch (Exception ex)
            {
                error = Translate("kleenestar.core:dashboard.widget.wql.invalid", ex.Message);

                return null;
            }
        }

        /// <summary>
        /// Copies the settings into a dictionary that ignores the case of the names.
        /// </summary>
        /// <param name="settings">The settings, or <see langword="null"/>.</param>
        /// <returns>The copy.</returns>
        private static Dictionary<string, string> Normalize(IReadOnlyDictionary<string, string> settings)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (var (key, value) in settings ?? new Dictionary<string, string>())
            {
                if (!string.IsNullOrWhiteSpace(key))
                {
                    result[key] = value;
                }
            }

            return result;
        }
    }
}
