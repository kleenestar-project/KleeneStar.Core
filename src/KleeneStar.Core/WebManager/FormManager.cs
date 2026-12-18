using KleeneStar.Core.WebParameter;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using KleeneStar.Model.Forms;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using WebExpress.WebCore;
using WebExpress.WebCore.WebComponent;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// Defines the contract for managing forms, including adding, retrieving, and removing, as well as
    /// handling form-related events.
    /// </summary>
    public sealed class FormManager : IFormManager
    {
        private readonly IComponentHub _componentHub;
        private readonly IHttpServerContext _httpServerContext;

        /// <summary>
        /// Gets the reserved name used for the standard form that is automatically
        /// created for each class.
        /// </summary>
        public const string StandardFormName = "Standard";

        /// <summary>
        /// An event that fires when an form is added.
        /// </summary>
        public event EventHandler<Form> FormAdded;

        /// <summary>
        /// An event that fires when an form is udpated.
        /// </summary>
        public event EventHandler<Form> FormUpdated;

        /// <summary>
        /// An event that fires when an form is removed.
        /// </summary>
        public event EventHandler<Form> FormRemoved;

        /// <summary>
        /// Gets the collection of form names that are reserved and cannot be used for custom forms.
        /// </summary>
        /// <remarks>
        /// The reserved names typically represent system-defined routes and are not available
        /// for user-defined or custom form creation.
        /// </remarks>
        public static IEnumerable<string> ReservedFormNames =>
        [
            "default", "admin", "system", "assets", "api", "workspace",
            "workspaces", "icons", "setting"
        ];

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="componentHub">The component hub.</param>
        /// <param name="httpServerContext">The reference to the context of the host.</param>
        [SuppressMessage("CodeQuality", "IDE0051:Remove unused private members", Justification = "Used via Reflection.")]
        private FormManager(IComponentHub componentHub, IHttpServerContext httpServerContext)
        {
            _componentHub = componentHub;
            _httpServerContext = httpServerContext;
        }

        /// <summary>
        /// Returns a form based on its id.
        /// </summary>
        /// <param name="formId">The id of the form.</param>
        /// <returns>The form.</returns>
        public Form GetForm(Guid formId)
        {
            var query = new Query<Form>()
                .Where(x => x.Id == formId)
                .WithPaging(0, 1);

            return ModelHub.GetForms(query)
                .FirstOrDefault();
        }

        /// <summary>
        /// Returns a form together with its complete structural tree (tabs, groups, and
        /// field references). Used by the form editor to load the full aggregate.
        /// </summary>
        /// <param name="formId">The id of the form.</param>
        /// <returns>The fully populated form, or <c>null</c> if no such form exists.</returns>
        public Form GetFormWithStructure(Guid formId)
        {
            return ModelHub.GetFormWithStructure(formId);
        }

        /// <summary>
        /// Replaces the structural tree of a form with the contents of the supplied
        /// snapshot, applying optimistic concurrency control via the form's version
        /// counter.
        /// </summary>
        /// <param name="formId">The id of the form to update.</param>
        /// <param name="snapshot">The new structure to persist.</param>
        /// <param name="expectedVersion">
        /// The version the caller saw when loading the form. The save fails with a
        /// <see cref="Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException"/> when the
        /// server has moved on.
        /// </param>
        /// <param name="discardDraft">
        /// Whether the save publishes the form's draft, which then ends in the same transaction.
        /// </param>
        /// <returns>The new version number after the save.</returns>
        public int SaveFormStructure(Guid formId, FormStructureSnapshot snapshot, int expectedVersion, bool discardDraft = false)
        {
            var newVersion = ModelHub.SaveFormStructure(formId, snapshot, expectedVersion, discardDraft);

            var form = GetForm(formId);
            if (form is not null)
            {
                FormUpdated?.Invoke(this, form);
            }

            return newVersion;
        }

        /// <summary>
        /// Returns the unpublished draft of the structure of a form.
        /// </summary>
        /// <param name="formId">The id of the form.</param>
        /// <returns>The draft, or <c>null</c> when the form has none.</returns>
        public FormDraft GetDraft(Guid formId)
        {
            return ModelHub.GetFormDraft(formId);
        }

        /// <summary>
        /// Stores the structure as the unpublished draft of a form, unless it was edited on top
        /// of another revision than the one stored.
        /// </summary>
        /// <param name="formId">The id of the form.</param>
        /// <param name="content">The drafted structure (JSON) as the editor sent it.</param>
        /// <param name="expectedRevision">The revision the structure was edited on top of.</param>
        /// <param name="updaterId">The identity that wrote the change, or <c>null</c>.</param>
        /// <returns>The stored draft, or <c>null</c> when the revision is stale or the form
        /// does not exist.</returns>
        public FormDraft StoreDraft(Guid formId, string content, int expectedRevision, Guid? updaterId)
        {
            return ModelHub.StoreFormDraft(formId, content, expectedRevision, updaterId);
        }

        /// <summary>
        /// Discards the unpublished draft of a form. No-op when the form has none.
        /// </summary>
        /// <param name="formId">The id of the form.</param>
        public void RemoveDraft(Guid formId)
        {
            ModelHub.RemoveFormDraft(formId);
        }

        /// <summary>
        /// Returns a form based on its id.
        /// </summary>
        /// <param name="formId">The id of the form.</param>
        /// <returns>The form.</returns>
        public Form GetForm(FormIdParameter formId)
        {
            var guid = Guid.TryParse(formId.Value, out Guid id) ? id : Guid.Empty;

            return GetForm(guid);
        }

        /// <summary>
        /// Retrieves a collection of forms that satisfy the specified filter criteria.
        /// </summary>
        /// <param name="classId">The id of the class.</param>
        /// <returns>
        /// An enumerable collection of forms that match the given predicate. If no class 
        /// match, the collection will be empty.
        /// </returns>
        public IEnumerable<Form> GetForms(ClassIdParameter classId)
        {
            var guid = Guid.TryParse(classId.Value, out Guid id) ? id : Guid.Empty;
            var query = new Query<Form>()
                .WhereEquals(x => x.ClassId, guid);

            return ModelHub.GetForms(query);
        }

        /// <summary>
        /// Retrieves a collection of forms that satisfy the specified filter criteria.
        /// </summary>
        /// <param name="query">
        /// The query criteria used to filter the returned forms. Must not be null.
        /// </param>
        /// <returns>
        /// An enumerable collection of forms that match the given predicate. If no class 
        /// match, the collection will be empty.
        /// </returns>
        public IEnumerable<Form> GetForms(IQuery<Form> query)
        {
            return ModelHub.GetForms(query);
        }

        /// <summary>
        /// Retrieves a collection of forms that satisfy the specified filter criteria.
        /// </summary>
        /// <param name="query">
        /// The query criteria used to filter the returned forms. Must not be null.
        /// </param>
        /// <param name="context">
        /// The context in which the query is executed. Provides additional information or constraints 
        /// for the retrieval operation. Cannot be null.
        /// </param>
        /// <returns>
        /// An enumerable collection of forms that match the given predicate. If no class 
        /// match, the collection will be empty.
        /// </returns>
        public IEnumerable<Form> GetForms(IQuery<Form> query, IQueryContext context)
        {
            return ModelHub.GetForms(query, context as KleeneStarDbContext);
        }

        /// <summary>
        /// Adds a form to the manager.
        /// </summary>
        /// <param name="formEntity">The form to add. Cannot be null.</param>
        /// <returns>The current instance to allow for method chaining.</returns>
        public IFormManager Add(Form formEntity)
        {
            ArgumentNullException.ThrowIfNull(formEntity);

            ModelHub.Add(formEntity);

            FormAdded?.Invoke(this, formEntity);

            // create notification
            CoreHub.AddNotification("kleenestar.core:notification.title.created", "kleenestar.core:notification.form.created", formEntity);

            return this;
        }

        /// <summary>
        /// Update a form to the manager.
        /// </summary>
        /// <param name="formEntity">The form to updated. Cannot be null.</param>
        /// <returns>The current instance to allow for method chaining.</returns>
        public IFormManager Update(Form formEntity)
        {
            ArgumentNullException.ThrowIfNull(formEntity);

            ModelHub.Update(formEntity);

            FormUpdated?.Invoke(this, formEntity);

            // update notification
            CoreHub.AddNotification("kleenestar.core:notification.title.updated", "kleenestar.core:notification.form.updated", formEntity);

            return this;
        }

        /// <summary>
        /// Removes the specified form from the manager.
        /// </summary>
        /// <remarks>This method removes the specified form from the manager. If the form does
        /// not exist in the manager, no action is taken. Standard forms cannot be removed;
        /// attempting to remove a standard form is silently ignored.</remarks>
        /// <param name="formId">The form id to be removed. Must not be null.</param>
        /// <returns>The current instance to allow for method chaining.</returns>
        public IFormManager Remove(Guid formId)
        {
            var formEntry = GetForm(formId);

            if (formEntry is not null)
            {
                // prevent deletion of the standard form
                if (IsStandardForm(formEntry))
                {
                    return this;
                }

                ModelHub.Remove(formEntry);
                FormRemoved?.Invoke(this, formEntry);
            }

            return this;
        }

        /// <summary>
        /// Determines whether the specified form is the standard form of its class.
        /// </summary>
        /// <param name="formId">The unique identifier of the form to check.</param>
        /// <returns>
        /// <c>true</c> if the form is the standard form for its class; otherwise, <c>false</c>.
        /// </returns>
        public bool IsStandardForm(Guid formId)
        {
            var form = GetForm(formId);

            return form is not null && IsStandardForm(form);
        }

        /// <summary>
        /// Determines whether the specified form entity is a standard form.
        /// </summary>
        /// <param name="form">The form to check. Cannot be null.</param>
        /// <returns>
        /// <c>true</c> if the form's name matches the standard form name; otherwise, <c>false</c>.
        /// </returns>
        private static bool IsStandardForm(Form form)
        {
            return string.Equals(form.Name, StandardFormName, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Release of unmanaged resources reserved during use.
        /// </summary>
        public void Dispose()
        {
            GC.SuppressFinalize(this);
        }
    }
}
