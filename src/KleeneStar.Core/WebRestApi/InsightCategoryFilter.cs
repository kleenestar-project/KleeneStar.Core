using KleeneStar.Core.WebPermission;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// Provides the shared category selection for the insight sidebar and overview table.
    /// </summary>
    public static class InsightCategoryFilter
    {
        private const string Prefix = "insight-cat-";

        /// <summary>
        /// Gets the exclusive filter group of the insight overview.
        /// </summary>
        public const string Group = "insight-category";

        /// <summary>
        /// Lists the categories of readable insights in both states in alphabetical order.
        /// </summary>
        /// <returns>The distinct categories offered by the sidebar.</returns>
        public static IReadOnlyList<Category> GetCategories()
        {
            var query = ContentVisibility.Restrict(new Query<Insight>());

            return [.. CoreHub.InsightManager.GetInsightSummaries(query)
                .SelectMany(x => x.Categories)
                .Where(x => !string.IsNullOrWhiteSpace(x.Name))
                .DistinctBy(x => x.Id)
                .OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)];
        }

        /// <summary>
        /// Returns the filter identifier of a category in the insight overview.
        /// </summary>
        /// <param name="id">The identifier of the category.</param>
        /// <returns>The identifier used by the filter registry and the table request.</returns>
        public static string ToFilterId(Guid id)
        {
            return Prefix + id;
        }

        /// <summary>
        /// Narrows the overview query to the selected category while retaining all existing conditions.
        /// </summary>
        /// <param name="filters">The active filters of the overview.</param>
        /// <param name="query">The query to narrow.</param>
        /// <returns>The query restricted to the selected category, or the original query.</returns>
        public static IQuery<Insight> Apply(IEnumerable<string> filters, IQuery<Insight> query)
        {
            foreach (var filter in filters)
            {
                if (filter.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)
                    && Guid.TryParse(filter[Prefix.Length..], out var id))
                {
                    return query.Where(x => x.Categories.Any(c => c.Id == id));
                }
            }

            return query;
        }
    }
}
