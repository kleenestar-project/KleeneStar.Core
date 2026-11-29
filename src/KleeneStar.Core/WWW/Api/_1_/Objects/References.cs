using KleeneStar.Core.WebPermission;
using KleeneStar.Core.WebQuickfilter;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;
using WebExpress.WebIndex.Wql;
using WebExpress.WebUI.WebControl;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WWW.Api._1_.Objects
{
    /// <summary>
    /// Provides searchable target objects for a reference field across readable workspaces.
    /// </summary>
    [Cache]
    public sealed class References : RestApiSelection<ObjectEntity>
    {
        /// <summary>
        /// Returns the query mode used to translate WQL conditions into SQL.
        /// </summary>
        protected override WqlQueryMode QueryMode => WqlQueryMode.Translatable;

        /// <summary>
        /// Opens the context used to query the target objects.
        /// </summary>
        /// <returns>The database query context.</returns>
        protected override IQueryContext CreateContext()
        {
            return ModelHub.CreateDbContext();
        }

        /// <summary>
        /// Retrieves the objects offered by the stored filter and the current search.
        /// </summary>
        /// <param name="query">The selection query carrying the search conditions and paging.</param>
        /// <param name="context">The database query context.</param>
        /// <param name="request">The request carrying the reference field and retained selections.</param>
        /// <returns>The visible target objects, with retained choices first.</returns>
        protected override IEnumerable<RestApiSelectionItem> RetrieveItems(IQuery<ObjectEntity> query, IQueryContext context, IRequest request)
        {
            if (!Guid.TryParse(request.GetParameter("field")?.Value, out var fieldId)
                || CoreHub.FieldManager.GetField(fieldId) is not { FieldType: Model.Entities.FieldType.Reference } field
                || !ContentVisibility.MayReadObjectsOf(field.ClassId))
            {
                return [];
            }

            var allowed = new Query<ObjectEntity>() as IQuery<ObjectEntity>;
            if (!string.IsNullOrWhiteSpace(field.Wql))
            {
                var statement = WqlWithin.CreateParser<ObjectEntity>().Parse(field.Wql);
                if (statement is null || statement.HasErrors || statement.Filter is null)
                {
                    return [];
                }

                allowed = statement.ToQuery(QueryMode);
            }

            var selected = (request.GetParameter("selected")?.Value ?? string.Empty)
                .Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Select(value => Guid.TryParse(value, out var id) ? id : Guid.Empty)
                .Where(id => id != Guid.Empty)
                .Distinct()
                .Take(100)
                .ToArray();
            var rows = CoreHub.ObjectManager.GetObjects(
                query.And(allowed).OrderByAsc(item => item.Key).ThenByAsc(item => item.Id), context);
            if (selected.Length > 0)
            {
                var retained = CoreHub.ObjectManager.GetObjects(allowed.Where(item => selected.Contains(item.Id)), context);
                rows = retained.Concat(rows);
            }

            return rows.DistinctBy(item => item.Id)
                .Select(item => new RestApiSelectionItem
                {
                    Id = item.Id,
                    Text = WebControl.ObjectReferenceInput.GetObjectLabel(item),
                    Color = TypeColorSelection.Info.ToClass()
                })
                .ToList();
        }

        /// <summary>
        /// Narrows the target objects by key or summary as the user types.
        /// </summary>
        /// <param name="search">The text the user typed in the selection.</param>
        /// <param name="query">The current selection query.</param>
        /// <param name="request">The request carrying the input selection search term.</param>
        /// <returns>The selection query narrowed by the given text.</returns>
        protected override IQuery<ObjectEntity> Filter(string search, IQuery<ObjectEntity> query, IRequest request)
        {
            var term = (request.GetParameter("g")?.Value ?? search)?.Trim();
            return string.IsNullOrEmpty(term)
                ? query
                : query.WhereContainsIgnoreCase(item => item.Key, term)
                    .Or(new Query<ObjectEntity>().WhereContainsIgnoreCase(item => item.Summary, term));
        }
    }
}
