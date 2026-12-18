using KleeneStar.Core.WebParameter;
using KleeneStar.Model.Entities;
using KleeneStar.Model.Forms;
using System;
using System.Collections.Generic;
using WebExpress.WebCore.WebComponent;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// Defines the contract for managing forms, including adding, retrieving, and removing, as well as
    /// handling form-related events.
    /// </summary>
    /// <remarks>
    /// The interface provides methods for managing forms and events for tracking changes 
    /// to the form collection. Implementations of this interface should ensure thread
    /// safety if used in a multi-threaded environment.
    /// </remarks>
    public interface IFormManager : IComponentManager
    {
        /// <summary>
        /// An event that fires when an form is added.
        /// </summary>
        event EventHandler<Form> FormAdded;

        /// <summary>
        /// An event that fires when an form is udpated.
        /// </summary>
        event EventHandler<Form> FormUpdated;

        /// <summary>
        /// An event that fires when an form is removed.
        /// </summary>
        event EventHandler<Form> FormRemoved;

        /// <summary>
        /// Returns a form based on its id.
        /// </summary>
        /// <param name="formId">The id of the form.</param>
        /// <returns>The form.</returns>
        Form GetForm(Guid formId);

        /// <summary>
        /// Returns a form together with its complete structural tree (tabs, groups, and
        /// field references). Used by the form editor to load the full aggregate.
        /// </summary>
        /// <param name="formId">The id of the form.</param>
        /// <returns>The fully populated form, or <c>null</c> if no such form exists.</returns>
        Form GetFormWithStructure(Guid formId);

        /// <summary>
        /// Replaces the structural tree of a form with the contents of the supplied
        /// snapshot, applying optimistic concurrency control via the form's version
        /// counter.
        /// </summary>
        /// <param name="formId">The id of the form to update.</param>
        /// <param name="snapshot">The new structure to persist.</param>
        /// <param name="expectedVersion">
        /// The version the caller saw when loading the form. The save fails when the
        /// server has moved on.
        /// </param>
        /// <param name="discardDraft">
        /// Whether the save publishes the form's draft, which then ends in the same transaction.
        /// </param>
        /// <returns>The new version number after the save.</returns>
        int SaveFormStructure(Guid formId, FormStructureSnapshot snapshot, int expectedVersion, bool discardDraft = false);

        /// <summary>
        /// Returns the unpublished draft of the structure of a form.
        /// </summary>
        /// <param name="formId">The id of the form.</param>
        /// <returns>The draft, or <c>null</c> when the form has none.</returns>
        FormDraft GetDraft(Guid formId);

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
        FormDraft StoreDraft(Guid formId, string content, int expectedRevision, Guid? updaterId);

        /// <summary>
        /// Discards the unpublished draft of a form. No-op when the form has none.
        /// </summary>
        /// <param name="formId">The id of the form.</param>
        void RemoveDraft(Guid formId);

        /// <summary>
        /// Returns a form based on its id.
        /// </summary>
        /// <param name="formId">The id of the form.</param>
        /// <returns>The form.</returns>
        Form GetForm(FormIdParameter formId);

        /// <summary>
        /// Retrieves a collection of forms that satisfy the specified filter criteria.
        /// </summary>
        /// <param name="classId">The id of the class.</param>
        /// <returns>
        /// An enumerable collection of forms that match the given predicate. If no class 
        /// match, the collection will be empty.
        /// </returns>
        IEnumerable<Form> GetForms(ClassIdParameter classId);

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
        IEnumerable<Form> GetForms(IQuery<Form> query);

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
        IEnumerable<Form> GetForms(IQuery<Form> query, IQueryContext context);

        /// <summary>
        /// Adds a form to the manager.
        /// </summary>
        /// <param name="formEntity">The form to add. Cannot be null.</param>
        /// <returns>The current instance to allow for method chaining.</returns>
        IFormManager Add(Form formEntity);

        /// <summary>
        /// Update a form to the manager.
        /// </summary>
        /// <param name="formEntity">The form to updated. Cannot be null.</param>
        /// <returns>The current instance to allow for method chaining.</returns>
        IFormManager Update(Form formEntity);

        /// <summary>
        /// Removes the specified form from the manager.
        /// </summary>
        /// <remarks>This method removes the specified form from the manager. If the form does
        /// not exist in the manager, no action is taken. Standard forms cannot be removed.</remarks>
        /// <param name="formId">The form id to be removed. Must not be null.</param>
        /// <returns>The current instance to allow for method chaining.</returns>
        IFormManager Remove(Guid formId);

        /// <summary>
        /// Determines whether the specified form is the standard form of its class.
        /// </summary>
        /// <remarks>
        /// A standard form is the automatically created, non-deletable form that provides
        /// the three predefined views (new, edit, view) for a class. Each class has exactly
        /// one standard form. Standard forms are identified by the reserved name defined in
        /// <see cref="FormManager.StandardFormName"/>.
        /// </remarks>
        /// <param name="formId">The unique identifier of the form to check.</param>
        /// <returns>
        /// <c>true</c> if the form is the standard form for its class; otherwise, <c>false</c>.
        /// </returns>
        bool IsStandardForm(Guid formId);
    }
}
