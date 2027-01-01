using KleeneStar.Core.WebRestApi;
using KleeneStar.Core.WebAttribute;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WWW.Api._1_.Statuses
{
    /// <summary>
    /// Provides CRUD operations for workflow state items via a REST API.
    /// </summary>
    [Cache]
    [WriteScope(AccessTokenScope.WriteWorkflows)]
    public sealed class Index : global::KleeneStar.Core.WebRestApi.RestApiCrudClassStructure<Model.Entities.Status>
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Index()
        {
        }

        /// <summary>
        /// Returns the class a record belongs to, which decides who may change it.
        /// </summary>
        /// <param name="item">The record.</param>
        /// <returns>The class id.</returns>
        protected override System.Guid? ClassOf(Model.Entities.Status item)
        {
            return item?.ClassId;
        }

        /// <summary>
        /// Creates a new instance of an object that implements the IQueryContext interface.
        /// </summary>
        /// <returns>
        /// An IQueryContext instance that can be used to execute queries.
        /// </returns>
        protected override IQueryContext CreateContext()
        {
            return ModelHub.CreateDbContext();
        }

        /// <summary>
        /// Retrieves a queryable collection of index items that match the specified query criteria.
        /// </summary>
        /// <param name="query">
        /// An object containing the query parameters used to filter and select index items. Cannot 
        /// be null.
        /// </param>
        /// <param name="context">
        /// The context in which the query is executed. Provides additional information or constraints 
        /// for the retrieval operation. Cannot be null.
        /// </param>
        /// <param name="request">
        /// The request that provides the operational context.
        /// </param>
        /// <returns>
        /// A collection representing the filtered set of index items. 
        /// The collection may be empty if no items match the query.
        /// </returns>
        protected override IEnumerable<Model.Entities.Status> Retrieve(IQuery<Model.Entities.Status> query, IQueryContext context, IRequest request)
        {
            return CoreHub.StatusManager.GetStatuses(query, context);
        }

        /// <summary>
        /// Retrieves the data required to create a new workflow state entity.
        /// </summary>
        /// <param name="request">
        /// The request context containing parameters and metadata for the retrieval operation.
        /// </param>
        /// <returns>
        /// An object containing the information necessary to initialize a new workspace for creation.
        /// </returns>
        protected override IRestApiCrudResultRetrieve RetrieveForCreate(IRequest request)
        {
            return base.RetrieveForCreate(request);
        }

        /// <summary>
        /// Retrieves a result object containing default values and metadata for 
        /// copying a item.
        /// </summary>
        /// <param name="query">
        /// An object containing the query parameters used to filter and select index items. Cannot 
        /// be null.
        /// </param>
        /// <param name="request">The request.</param>
        /// <returns>
        /// A result instance representing the data and metadata required
        /// to initialize a new item for creation.
        /// </returns>
        protected override IRestApiCrudResultRetrieve RetrieveForClone(IQuery<Model.Entities.Status> query, IRequest request)
        {
            using var context = ModelHub.CreateDbContext();
            var data = CoreHub.StatusManager.GetStatuses(query, context)
                .FirstOrDefault();

            var newItem = new Model.Entities.Status()
            {
                Name = data.Name + " (Copy)",
                Description = data.Description,
                Icon = data.Icon,
                State = StatusState.Active
            };

            return RetrieveForClone(request, newItem);
        }

        /// <summary>
        /// Retrieves a workflow state identified by the specified key for update operations.
        /// </summary>
        /// <param name="query">
        /// An object containing the query parameters used to filter and select index items. Cannot 
        /// be null.
        /// </param>
        /// <param name="request">
        /// The request context containing additional information for the retrieval operation.
        /// </param>
        /// <returns>
        /// An object containing the workflow state associated with the specified id.
        /// </returns>
        protected override IRestApiCrudResultRetrieve RetrieveForUpdate(IQuery<Model.Entities.Status> query, IRequest request)
        {
            using var context = ModelHub.CreateDbContext();
            var data = CoreHub.StatusManager.GetStatuses(query, context)
                .FirstOrDefault();

            return RetrieveForUpdate(request, data);
        }

        /// <summary>
        /// Retrieves the workspace state entity identified by the specified ID in preparation for deletion.
        /// </summary>
        /// <param name="query">
        /// An object containing the query parameters used to filter and select index items. Cannot 
        /// be null.
        /// </param>
        /// <param name="request">
        /// The request context containing additional information for 
        /// the retrieval operation.
        /// </param>
        /// <returns>
        /// An object containing the workspace entity and related information required 
        /// for the delete operation.
        /// </returns>
        protected override IRestApiCrudResultRetrieveDelete RetrieveForDelete(IQuery<Model.Entities.Status> query, IRequest request)
        {
            using var context = ModelHub.CreateDbContext();
            var data = CoreHub.StatusManager.GetStatuses(query, context)
                .FirstOrDefault();

            return DeletePrompt.Ask(RetrieveForDelete(request, data), request, data?.Name);
        }

        /// <summary>
        /// Validate the data for create or update operations. When creating, existingItem will 
        /// be null and proposedItem contains the values to create. When updating, existingItem 
        /// is the currently persisted entity and proposedItem contains the incoming values to 
        /// validate.
        /// </summary>
        /// <param name="existingItem">
        /// The currently persisted item (null for create).
        /// </param>
        /// <param name="payload">
        /// The dynamic payload containing updated workflows.
        /// </param>
        /// <param name="request">
        /// The HTTP request providing additional context.
        /// </param>
        /// <returns>
        /// An IRestApiValidationResult indicating validation success or errors.
        /// </returns>
        protected override IRestApiValidationResult Validate(Model.Entities.Status existingItem, RestApiCrudFormData payload, IRequest request)
        {
            // the class is a reference the record cannot be stored without. Left to the
            // database it surfaces as a foreign key violation the caller cannot act on, so
            // it is named here instead.
            return base.Validate(existingItem, payload, request)
                .ValidateClass(payload, request, existingItem?.ClassId)
                .ValidateStatusCategory(payload, request, existingItem?.CategoryId);
        }

        /// <summary>
        /// Persists the newly created resource.
        /// Override this method in derived classes to implement the actual
        /// persistence logic and return a result describing the creation.
        /// </summary>
        /// <param name="fieldMap">
        /// The dynamic payload containing the workflows required to create the resource.
        /// </param>
        /// <param name="request">
        /// The HTTP request providing additional context for the creation process.
        /// </param>
        /// <param name="newItem">
        /// When the method returns, contains the newly created index item,
        /// or the default value if creation was not successful.
        /// </param>
        /// <returns>
        /// A result object containing information about the create operation,
        /// including the created resource.
        /// </returns>
        protected override IRestApiCrudResultCreate Create(RestApiCrudFormData fieldMap, IRequest request, out Model.Entities.Status newItem)
        {
            var id = Guid.NewGuid();
            newItem = new Model.Entities.Status(id)
            {
                Icon = CoreHub.GenerateIcon(id),
                State = StatusState.Active
            };

            fieldMap.BindTo(newItem);

            BindCategory(fieldMap, newItem);

            CoreHub.StatusManager.Add(newItem);

            return new RestApiCrudResultCreate();
        }

        /// <summary>
        /// Creates a new instance by copying data from the specified form workflows and 
        /// adds it to the class manager.
        /// </summary>
        /// <param name="existingItem">
        /// The existing item to use as a reference for the copy operation. This parameter 
        /// is not modified.
        /// </param>
        /// <param name="fieldMap">
        /// The form data containing field values to bind to the new instance. Cannot be null.
        /// </param>
        /// <param name="request">
        /// The current request context for the operation. Provides additional information or 
        /// services required during copying.
        /// </param>
        /// <param name="newItem">
        /// When this method returns, contains the newly created instance populated 
        /// with the provided form data.
        /// </param>
        /// <returns>
        /// A result object indicating the outcome of the create operation.
        /// </returns>
        protected override IRestApiCrudResultCreate Clone(Model.Entities.Status existingItem, RestApiCrudFormData fieldMap, IRequest request, out Model.Entities.Status newItem)
        {
            var id = Guid.NewGuid();
            newItem = new Model.Entities.Status(id)
            {
                Icon = CoreHub.GenerateIcon(id),
                State = StatusState.Active
            };

            fieldMap.BindTo(newItem);

            BindCategory(fieldMap, newItem);

            // a copy stays in the class of its original when the payload names none
            if (newItem.ClassId == Guid.Empty)
            {
                newItem.ClassId = existingItem?.ClassId ?? Guid.Empty;
            }

            CoreHub.StatusManager.Add(newItem);

            return new RestApiCrudResultCreate();
        }

        /// <summary>
        /// Updates the data record.
        /// </summary>
        /// <param name="existingItem">
        /// The currently persisted item.
        /// </param>
        /// <param name="payload">
        /// The dynamic payload containing updated fields.
        /// </param>
        /// <param name="request">
        /// The HTTP request providing additional context.
        /// </param>
        protected override IRestApiCrudResultUpdate Update(Model.Entities.Status existingItem, RestApiCrudFormData payload, IRequest request)
        {
            var res = base.Update(existingItem, payload, request);

            BindCategory(payload, existingItem);

            CoreHub.StatusManager.Update(existingItem);

            return res;
        }

        /// <summary>
        /// Deletes the specified resource.
        /// </summary>
        /// <param name="existingItem">
        /// The currently persisted item that is to be deleted.
        /// </param>
        /// <param name="request">
        /// The HTTP request providing additional context for the delete operation.
        /// </param>
        /// <returns>
        /// A result object containing information about the delete operation.
        /// </returns>
        protected override IRestApiCrudResultDelete Delete(Model.Entities.Status existingItem, IRequest request)
        {
            CoreHub.StatusManager.Remove(existingItem.Id);

            return base.Delete(existingItem, request);
        }

        /// <summary>
        /// Binds the category the status belongs to from the payload.
        /// </summary>
        /// <remarks>
        /// The category selection submits its value under the name of the navigation
        /// property, while the reference the record carries is the foreign key. The binder
        /// matches by property name and therefore does not see it under that name.
        /// </remarks>
        /// <param name="fieldMap">The payload carrying the reference.</param>
        /// <param name="item">The item to bind it to.</param>
        private static void BindCategory(RestApiCrudFormData fieldMap, Model.Entities.Status item)
        {
            if (fieldMap.TryGetGuid(nameof(Model.Entities.Status.Category), out var categoryId))
            {
                item.CategoryId = categoryId;
            }
        }

    }
}
