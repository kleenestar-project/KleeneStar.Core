using KleeneStar.Core.WebQuickfilter;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace KleeneStar.Core.WebSeed
{
    /// <summary>
    /// Hands every tab a copy of the quickfilters its views used to share.
    /// </summary>
    /// <remarks>
    /// The quickfilters users defined were stored once per overview or insight - every tab of
    /// a workspace's issues, of its assets or of an insight offered the same ones. Every tab now
    /// keeps quickfilters of its own, stored under the view key narrowed to the tab
    /// (<see cref="CustomQuickfilterSupport.TabViewKey"/>), so a filter stored the old way would
    /// no longer be offered anywhere. This seed copies each such filter into every tab whose bar
    /// offered it - with its name, expression, author, sharing and order - and removes the
    /// original. A filter whose overview has no tab is left as it was. Once no filter is stored
    /// the old way the seed finds nothing to do, so it is safe on every start.
    /// <para>
    /// The Scrum tabs are left out, since their bar offered no user-defined filters before, and
    /// so is the reports tab of an insight, which has no bar.
    /// </para>
    /// </remarks>
    public sealed class QuickfilterTabSeed : IDatabaseSeed
    {
        /// <summary>
        /// Gets the key the seed is logged under.
        /// </summary>
        public string Key => "kleenestar.core.quickfiltertabs";

        /// <summary>
        /// Gets the position of the seed among the others; it reads tabs only, so it runs first.
        /// </summary>
        public int Order => 10;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public QuickfilterTabSeed()
        {
        }

        /// <summary>
        /// Copies every quickfilter stored for a whole overview or insight into its tabs.
        /// </summary>
        /// <param name="db">The database context.</param>
        /// <returns>A task completing when the copies are stored.</returns>
        public async Task SeedAsync(KleeneStarDbContext db)
        {
            ArgumentNullException.ThrowIfNull(db);

            var issues = WWW.Api._1_.Issues._workspacekey_.Quickfilter.ViewKey;
            var assets = WWW.Api._1_.Assets._workspacekey_.KanbanQuickfilter.ViewKey;
            var insight = WebInsight.InsightScope.QuickfilterView;

            var legacy = await db.CustomQuickfilters
                .Where(x => x.ViewKey == issues || x.ViewKey == assets || x.ViewKey == insight)
                .ToListAsync();

            if (legacy.Count == 0)
            {
                return;
            }

            var workspaces = await db.Workspaces.ToListAsync();
            var objectViews = await db.ObjectViews.ToListAsync();
            var insightViews = await db.InsightViews.ToListAsync();

            foreach (var filter in legacy)
            {
                var tabs = filter.ViewKey switch
                {
                    _ when filter.ViewKey == issues => WorkspaceTabs(filter.ContextKey, ObjectKind.Issue, workspaces, objectViews),
                    _ when filter.ViewKey == assets => WorkspaceTabs(filter.ContextKey, ObjectKind.Asset, workspaces, objectViews),
                    _ => InsightTabs(filter.ContextKey, insightViews)
                };

                if (tabs.Count == 0)
                {
                    continue;
                }

                foreach (var tab in tabs)
                {
                    db.CustomQuickfilters.Add(new CustomQuickfilter(Guid.NewGuid())
                    {
                        Name = filter.Name,
                        ViewKey = $"{filter.ViewKey}{CustomQuickfilterSupport.TabSeparator}{tab:D}",
                        ContextKey = filter.ContextKey,
                        Query = filter.Query,
                        OwnerId = filter.OwnerId,
                        Shared = filter.Shared,
                        Ordinal = filter.Ordinal,
                        Created = filter.Created,
                        Updated = filter.Updated
                    });
                }

                db.CustomQuickfilters.Remove(filter);
            }

            await db.SaveChangesAsync();
        }

        /// <summary>
        /// Returns the tabs of a workspace overview whose bar offered user-defined filters.
        /// </summary>
        /// <param name="workspaceKey">The key of the workspace, as the filter stored it.</param>
        /// <param name="kind">The object kind of the overview.</param>
        /// <param name="workspaces">The workspaces.</param>
        /// <param name="views">The tabs of all overviews.</param>
        /// <returns>The ids of the tabs; empty when the workspace is gone or has none.</returns>
        private static IReadOnlyList<Guid> WorkspaceTabs(string workspaceKey, string kind, IEnumerable<Workspace> workspaces, IEnumerable<ObjectView> views)
        {
            var workspace = workspaces.FirstOrDefault(x => string.Equals(x.Key, workspaceKey, StringComparison.OrdinalIgnoreCase));

            if (workspace is null)
            {
                return [];
            }

            return [.. views
                .Where(x => x.WorkspaceId == workspace.Id
                    && string.Equals(x.Kind, kind, StringComparison.OrdinalIgnoreCase)
                    && x.ViewType is not ObjectViewType.ScrumSprint and not ObjectViewType.ScrumBacklog)
                .Select(x => x.Id)];
        }

        /// <summary>
        /// Returns the tabs of an insight whose bar offered user-defined filters.
        /// </summary>
        /// <param name="insightId">The id of the insight, as the filter stored it.</param>
        /// <param name="views">The tabs of all insights.</param>
        /// <returns>The ids of the tabs; empty when the insight is gone or has none.</returns>
        private static IReadOnlyList<Guid> InsightTabs(string insightId, IEnumerable<InsightView> views)
        {
            if (!Guid.TryParse(insightId, out var id))
            {
                return [];
            }

            return [.. views
                .Where(x => x.InsightId == id && !string.Equals(x.ViewType, InsightViewTypes.Reports, StringComparison.OrdinalIgnoreCase))
                .Select(x => x.Id)];
        }
    }
}
