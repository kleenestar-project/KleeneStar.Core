using KleeneStar.Core.WebControl;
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
    /// Provides searchable target objects using the current workspace or the configured reference filter.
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
        /// <param name="request">The request carrying the reference field, workspace, retained selections, and the values the filter depends on.</param>
        /// <returns>The visible target objects, with retained choices first.</returns>
        protected override IEnumerable<RestApiSelectionItem> RetrieveItems(IQuery<ObjectEntity> query, IQueryContext context, IRequest request)
        {
            if (!Guid.TryParse(request.GetParameter("field")?.Value, out var fieldId)
                || CoreHub.FieldManager.GetField(fieldId) is not { } field
                || field.FieldType is not (Model.Entities.FieldType.Reference or Model.Entities.FieldType.CascadingReference)
                || !ContentVisibility.MayReadObjectsOf(field.ClassId))
            {
                return [];
            }

            var allowed = new Query<ObjectEntity>() as IQuery<ObjectEntity>;
            if (field.FieldType == Model.Entities.FieldType.CascadingReference)
            {
                var levels = CascadingReference.Read(field.ReferenceLevels);
                var path = CascadingReference.ReadPath(request.GetParameter("path")?.Value);
                var db = (KleeneStarDbContext)context;
                if (path is null || path.Length >= levels.Count || !CascadingReference.Matches(db, levels, path))
                {
                    return [];
                }

                var level = levels[path.Length];
                var parent = path.Length == 0 ? (Guid?)null : path[^1];
                if (request.GetParameter("sourceFields")?.Value == "true")
                {
                    if (level.Source != CascadingReference.ReferenceSource || parent is not Guid source)
                    {
                        return [];
                    }

                    var matching = CoreHub.ObjectManager.GetObjects(CascadingReference.Candidates(db, level, source), db)
                        .Select(item => item.Id).ToHashSet();
                    var selectedTarget = Guid.TryParse(request.GetParameter("selected")?.Value, out var selectedId)
                        ? selectedId : Guid.Empty;
                    return [.. CascadingReference.ReadReferences(db, source)
                        .Where(entry => entry.Targets.Any(matching.Contains))
                        .OrderByDescending(entry => entry.Targets.Contains(selectedTarget))
                        .Select(entry => new RestApiSelectionItem { Id = entry.Field.Id, Text = entry.Field.DisplayName ?? entry.Field.Name })];
                }

                var sourceField = request.GetParameter("sourceField")?.Value;
                if (!string.IsNullOrEmpty(sourceField) && !Guid.TryParse(sourceField, out _))
                {
                    return [];
                }
                allowed = CascadingReference.Candidates(db, level, parent,
                    string.IsNullOrEmpty(sourceField) ? null : Guid.Parse(sourceField));
            }
            else if (!string.IsNullOrWhiteSpace(field.Wql))
            {
                allowed = ReferenceFilter.Query(field, source => request.GetParameter(ReferenceFilter.SourceParameter(source))?.Value);

                // a field the filter depends on is empty, or the filter no longer parses
                if (allowed is null)
                {
                    return [];
                }
            }
            else
            {
                var workspace = request.GetParameter("workspace")?.Value;
                var workspaceId = workspace is null
                    ? CoreHub.ClassManager.GetClass(field.ClassId)?.WorkspaceId ?? Guid.Empty
                    : Guid.TryParse(workspace, out var id) ? id : Guid.Empty;
                if (workspaceId == Guid.Empty)
                {
                    return [];
                }

                allowed = allowed.WhereEquals(item => item.WorkspaceId, workspaceId);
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
                    Text = ObjectReferenceInput.GetObjectLabel(item),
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
