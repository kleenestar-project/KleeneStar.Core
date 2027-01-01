using KleeneStar.Core.WebAttribute;
using KleeneStar.Model;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WWW.Api._1_.Workflows
{
    /// <summary>
    /// The draft endpoint of the workflow designer: the unpublished states and transitions of a
    /// workflow, written after every change and never seen by the objects moving through it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// GET answers whether a draft exists, PUT stores it and DELETE discards it; the revision
    /// check comes from <see cref="RestApiWorkflowDraft"/> and is repeated inside the store
    /// (<see cref="WebManager.IWorkflowManager.StoreDraft"/>), so two administrators drafting the
    /// same workflow cannot overwrite each other unnoticed.
    /// </para>
    /// <para>
    /// Nothing publishes here: <see cref="WorkflowEditor"/> applies the workflow and ends the
    /// draft. A draft is held to the statuses the class offers, as its publication is.
    /// </para>
    /// <para>
    /// Only the administrators of the workflow's class may draft, and not a workflow managed by
    /// its blueprint; the base class offers no virtual entry points, so a refusal travels as a
    /// <see cref="RestApiRefusal"/> the designer shows.
    /// </para>
    /// </remarks>
    [Title("Workflow editor draft")]
    [WriteScope(Model.Entities.AccessTokenScope.WriteWorkflows)]
    public sealed class WorkflowEditorDraft : RestApiWorkflowDraft
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public WorkflowEditorDraft()
        {
        }

        /// <summary>
        /// Creates a query context backed by the application's database.
        /// </summary>
        /// <returns>The shared <see cref="KleeneStarDbContext"/>.</returns>
        protected override IQueryContext CreateContext()
        {
            return ModelHub.CreateDbContext();
        }

        /// <summary>
        /// Returns the draft of the workflow.
        /// </summary>
        /// <param name="workflowId">The id of the workflow.</param>
        /// <param name="context">The query context.</param>
        /// <param name="request">The current request.</param>
        /// <returns>The draft, or <c>null</c> when the workflow has none.</returns>
        protected override RestApiWorkflowDraftItem RetrieveDraft(string workflowId, IQueryContext context, IRequest request)
        {
            var draft = CoreHub.WorkflowManager.GetDraft(Authorize(workflowId, request));

            if (draft is null)
            {
                return null;
            }

            return new RestApiWorkflowDraftItem
            {
                Workflow = WorkflowEditor.ReadDraft(draft.Content),
                // SQLite hands the stored UTC time back without its kind
                Updated = DateTime.SpecifyKind(draft.Updated, DateTimeKind.Utc),
                Revision = draft.Revision
            };
        }

        /// <summary>
        /// Stores the draft and advances its revision, unless another save landed on top of the
        /// revision it was edited on.
        /// </summary>
        /// <param name="workflowId">The id of the workflow.</param>
        /// <param name="workflow">The drafted workflow, carrying the revision it was edited on top of.</param>
        /// <param name="context">The query context.</param>
        /// <param name="request">The current request.</param>
        /// <returns>The stored draft, or <c>null</c> to refuse a stale save.</returns>
        protected override RestApiWorkflowDraftItem StoreDraft(string workflowId, RestApiWorkflowResult workflow, IQueryContext context, IRequest request)
        {
            var guid = Authorize(workflowId, request);
            var identityId = CoreHub.SessionManager.GetCurrentIdentityId(request);
            var stored = CoreHub.WorkflowManager.StoreDraft
            (
                guid,
                WorkflowEditor.WriteDraft(workflow),
                workflow.DraftRevision,
                identityId == Guid.Empty ? null : identityId
            );

            if (stored is null)
            {
                return null;
            }

            return new RestApiWorkflowDraftItem
            {
                Workflow = workflow,
                Updated = DateTime.SpecifyKind(stored.Updated, DateTimeKind.Utc),
                Revision = stored.Revision
            };
        }

        /// <summary>
        /// Discards the draft, leaving the published workflow standing.
        /// </summary>
        /// <param name="workflowId">The id of the workflow.</param>
        /// <param name="context">The query context.</param>
        /// <param name="request">The current request.</param>
        protected override void DeleteDraft(string workflowId, IQueryContext context, IRequest request)
        {
            CoreHub.WorkflowManager.RemoveDraft(Authorize(workflowId, request));
        }

        /// <summary>
        /// Returns the statuses a drafted state may stand for: the active statuses of the class
        /// and the classes it inherits from, which the designer's state picker offers.
        /// </summary>
        /// <param name="workflowId">The id of the workflow.</param>
        /// <param name="context">The query context.</param>
        /// <param name="request">The current request.</param>
        /// <returns>The catalog.</returns>
        protected override IEnumerable<RestApiWorkflowState> RetrieveStateCatalog(string workflowId, IQueryContext context, IRequest request)
        {
            var guid = Authorize(workflowId, request);
            var db = (KleeneStarDbContext)context;
            var classId = db.Workflows.AsNoTracking().Where(w => w.Id == guid).Select(w => w.ClassId).First();

            return [.. WorkflowEditor.AvailableStatuses(db, classId)
                .AsNoTracking()
                .Select(x => new { x.Id, x.Name })
                // format GUIDs in .NET to match the state picker regardless of database casing
                .AsEnumerable()
                .Select(x => new RestApiWorkflowState { Id = x.Id.ToString(), Label = x.Name })];
        }

        /// <summary>
        /// Returns the states of the published workflow, whose labels the catalog check accepts.
        /// </summary>
        /// <param name="workflowId">The id of the workflow.</param>
        /// <param name="context">The query context.</param>
        /// <param name="request">The current request.</param>
        /// <returns>The published states.</returns>
        protected override IEnumerable<RestApiWorkflowState> RetrievePublishedStates(string workflowId, IQueryContext context, IRequest request)
        {
            return WorkflowEditor.PublishedStates((KleeneStarDbContext)context, Authorize(workflowId, request));
        }

        /// <summary>
        /// Resolves the workflow and refuses a caller who may not draft it.
        /// </summary>
        /// <param name="workflowId">The id of the workflow.</param>
        /// <param name="request">The current request.</param>
        /// <returns>The id of the workflow.</returns>
        /// <exception cref="RestApiRefusal">The workflow is unknown, managed by its blueprint, or
        /// the caller does not administer its class.</exception>
        private static Guid Authorize(string workflowId, IRequest request)
        {
            if (!Guid.TryParse(workflowId, out var guid) || !WorkflowEditor.MayDraft(guid, request))
            {
                throw new RestApiRefusal(I18N.Translate(request, "kleenestar.core:workflow.editor.draft.forbidden"));
            }

            return guid;
        }
    }
}
