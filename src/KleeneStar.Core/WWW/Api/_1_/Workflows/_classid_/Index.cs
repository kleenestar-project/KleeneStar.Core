using KleeneStar.Core.WebAttribute;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebRestApi;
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

namespace KleeneStar.Core.WWW.Api._1_.Workflows._classid_
{
    /// <summary>
    /// Lists active workflows available to a field of the addressed class.
    /// </summary>
    [ClassIdSegment]
    [Cache]
    public sealed class Index : RestApiSelection<Model.Entities.Workflow>
    {
        /// <summary>
        /// Gets the query mode for database filtering.
        /// </summary>
        protected override WqlQueryMode QueryMode => WqlQueryMode.Translatable;

        /// <summary>
        /// Opens the workflow database.
        /// </summary>
        /// <returns>The query context for the current request.</returns>
        protected override IQueryContext CreateContext()
        {
            return ModelHub.CreateDbContext();
        }

        /// <summary>
        /// Limits the selection to names containing the search text.
        /// </summary>
        /// <param name="search">The text entered into the workflow picker.</param>
        /// <param name="query">The workflow query.</param>
        /// <param name="request">The selection request.</param>
        /// <returns>The filtered query.</returns>
        protected override IQuery<Model.Entities.Workflow> Filter(string search, IQuery<Model.Entities.Workflow> query, IRequest request)
        {
            return string.IsNullOrWhiteSpace(search) || search == "null"
                ? query
                : query.WhereContainsIgnoreCase(x => x.Name, search);
        }

        /// <summary>
        /// Narrows the workflows to those a field of the class may be offered, ordered by name.
        /// </summary>
        /// <param name="query">The search and paging criteria.</param>
        /// <param name="context">The database context.</param>
        /// <param name="classId">The class owning the field.</param>
        /// <param name="chosen">Whether chosen values are asked for, which includes the workflows
        /// the fields of the class already hold.</param>
        /// <returns>The narrowed query.</returns>
        private static IQuery<Model.Entities.Workflow> Narrow(IQuery<Model.Entities.Workflow> query, KleeneStarDbContext context, Guid classId, bool chosen)
        {
            var classIds = ClassStructureScope.Resolve(classId, CoreHub.ClassManager.GetClass).Keys.ToArray();
            var held = chosen
                ? context.Fields
                    .Where(x => classIds.Contains(x.ClassId) && x.WorkflowId != null)
                    .Select(x => x.WorkflowId.Value)
                    .ToArray()
                : [];

            return query
                .Where(x => (classIds.Contains(x.ClassId) && x.State == WorkflowState.Active) || held.Contains(x.Id))
                .OrderByAsc(x => x.Name);
        }

        /// <summary>
        /// Returns the active workflows of the class and its base classes for field configuration,
        /// ordered by name. A request for chosen values (<c>ids</c>) is also answered for a
        /// workflow one of these classes' fields already holds, whatever its state or class, so
        /// that a stored value is never shown as nothing chosen.
        /// </summary>
        /// <param name="query">The search and paging criteria.</param>
        /// <param name="context">The database context.</param>
        /// <param name="request">The request identifying the class and its administrator.</param>
        /// <returns>The matching workflow identifiers and names.</returns>
        protected override IEnumerable<RestApiSelectionItem> RetrieveItems(IQuery<Model.Entities.Workflow> query, IQueryContext context, IRequest request)
        {
            if (!Guid.TryParse(request.GetParameter<ClassIdParameter>()?.Value, out var classId)
                || !ContentAuthorization.MayAdminister(classId, request))
            {
                return [];
            }

            var chosen = !string.IsNullOrWhiteSpace(request.GetParameter("ids")?.Value);
            query = Narrow(query, (KleeneStarDbContext)context, classId, chosen);

            return CoreHub.WorkflowManager.GetWorkflows(query, context)
                .Select(x => new RestApiSelectionItem { Id = x.Id, Text = x.Name });
        }
    }
}
