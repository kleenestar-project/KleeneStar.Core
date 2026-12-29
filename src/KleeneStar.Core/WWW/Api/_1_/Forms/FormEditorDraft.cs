using KleeneStar.Core.WebAttribute;
using KleeneStar.Model;
using System;
using System.Collections.Generic;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WWW.Api._1_.Forms
{
    /// <summary>
    /// The draft endpoint of the form editor: the unpublished structure of a form, written after
    /// every change and never seen by the masks in use.
    /// </summary>
    /// <remarks>
    /// <para>
    /// GET answers whether a draft exists, PUT stores it and DELETE discards it; the revision
    /// check comes from <see cref="RestApiFormEditorDraft{TIndexItem}"/> and is repeated inside
    /// the store (<see cref="WebManager.IFormManager.StoreDraft"/>), so two administrators
    /// drafting the same form cannot overwrite each other unnoticed.
    /// </para>
    /// <para>
    /// Nothing publishes here: <see cref="FormEditor"/> applies the structure and ends the draft
    /// in the same transaction. A draft is held to the rules its publication is held to - the
    /// labels of field nodes are locked, and every field node has to name a field of the class
    /// once - so a publication does not fail over something the draft was allowed to contain.
    /// </para>
    /// <para>
    /// Only the administrators of the form's class may draft; the base class offers no virtual
    /// entry points, so a refusal travels as a <see cref="RestApiRefusal"/> the editor shows.
    /// </para>
    /// </remarks>
    [Title("Form structure draft")]
    [WriteScope(Model.Entities.AccessTokenScope.WriteForms)]
    public sealed class FormEditorDraft : RestApiFormEditorDraft<Model.Entities.Form>
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public FormEditorDraft()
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
        /// Retrieves the unpublished draft of the form.
        /// </summary>
        /// <param name="formId">The id of the form.</param>
        /// <param name="context">The query context.</param>
        /// <param name="request">The current request.</param>
        /// <returns>The draft, or <c>null</c> when the form has none.</returns>
        protected override RestApiFormEditorDraftItem RetrieveDraft(string formId, IQueryContext context, IRequest request)
        {
            var draft = CoreHub.FormManager.GetDraft(Authorize(formId, request));

            if (draft is null)
            {
                return null;
            }

            var structure = FormEditor.ReadDraft(draft.Content);

            // the editor shows the published description as words (see FormEditor.Refresh)
            structure.FormDescription = FormEditor.Published(formId)?.FormDescription ?? structure.FormDescription;

            return new RestApiFormEditorDraftItem
            {
                Structure = structure,
                // SQLite hands the stored UTC time back without its kind
                Updated = DateTime.SpecifyKind(draft.Updated, DateTimeKind.Utc),
                Revision = draft.Revision
            };
        }

        /// <summary>
        /// Stores the structure as the unpublished draft, unless another save landed on top of
        /// the revision it was edited on.
        /// </summary>
        /// <param name="formId">The id of the form.</param>
        /// <param name="item">The drafted structure, carrying the revision it was edited on top of.</param>
        /// <param name="context">The query context.</param>
        /// <param name="request">The current request.</param>
        /// <returns>The stored draft, or <c>null</c> to refuse a stale save.</returns>
        protected override RestApiFormEditorDraftItem StoreDraft(string formId, RestApiFormEditorItem item, IQueryContext context, IRequest request)
        {
            var guid = Authorize(formId, request);
            var effective = WebManager.FormInheritance.GetStructure(guid);

            try
            {
                // the same translation the publication runs, so a field the class does not
                // define, or one placed twice, is refused now rather than when publishing
                _ = FormEditor.ToSnapshot(item, effective);
            }
            catch (InvalidOperationException ex)
            {
                throw new RestApiRefusal(ex.Message, ex);
            }

            // the revision belongs to the draft, not to the structure the form endpoint answers
            var revision = item.DraftRevision;
            item.DraftRevision = 0;

            var identityId = CoreHub.SessionManager.GetCurrentIdentityId(request);
            var stored = CoreHub.FormManager.StoreDraft
            (
                guid,
                FormEditor.WriteDraft(item),
                revision,
                identityId == Guid.Empty ? null : identityId
            );

            if (stored is null)
            {
                return null;
            }

            return new RestApiFormEditorDraftItem
            {
                Structure = item,
                Updated = DateTime.SpecifyKind(stored.Updated, DateTimeKind.Utc),
                Revision = stored.Revision
            };
        }

        /// <summary>
        /// Discards the draft, leaving the published structure standing.
        /// </summary>
        /// <param name="formId">The id of the form.</param>
        /// <param name="context">The query context.</param>
        /// <param name="request">The current request.</param>
        protected override void DeleteDraft(string formId, IQueryContext context, IRequest request)
        {
            CoreHub.FormManager.RemoveDraft(Authorize(formId, request));
        }

        /// <summary>
        /// Locks the labels of field nodes in the draft as the form endpoint does.
        /// </summary>
        /// <param name="formId">The id of the form.</param>
        /// <param name="context">The query context.</param>
        /// <param name="request">The current request.</param>
        /// <returns>The locked node kinds.</returns>
        protected override IEnumerable<string> RetrieveNonRenamableNodeKinds(string formId, IQueryContext context, IRequest request)
        {
            return ["field"];
        }

        /// <summary>
        /// Retrieves the published structure the labels of a draft are checked against.
        /// </summary>
        /// <param name="formId">The id of the form.</param>
        /// <param name="context">The query context.</param>
        /// <param name="request">The current request.</param>
        /// <returns>The published structure, or <c>null</c> for an unknown form.</returns>
        protected override RestApiFormEditorItem RetrievePublished(string formId, IQueryContext context, IRequest request)
        {
            return FormEditor.Published(formId);
        }

        /// <summary>
        /// Retrieves the field catalog that gives a locked field node its label.
        /// </summary>
        /// <param name="formId">The id of the form.</param>
        /// <param name="context">The query context.</param>
        /// <param name="request">The current request.</param>
        /// <returns>The catalog fields.</returns>
        protected override IEnumerable<RestApiFormEditorFieldItem> RetrieveCatalog(string formId, IQueryContext context, IRequest request)
        {
            return FormEditor.Catalog(formId);
        }

        /// <summary>
        /// Resolves the form and refuses a caller who does not administer its class.
        /// </summary>
        /// <param name="formId">The id of the form.</param>
        /// <param name="request">The current request.</param>
        /// <returns>The id of the form.</returns>
        /// <exception cref="RestApiRefusal">The form is unknown or the caller may not draft it.</exception>
        private static Guid Authorize(string formId, IRequest request)
        {
            if (!Guid.TryParse(formId, out var guid) || !FormEditor.MayDraft(guid, request))
            {
                throw new RestApiRefusal(I18N.Translate(request, "kleenestar.core:form.editor.draft.forbidden"));
            }

            return guid;
        }
    }
}
