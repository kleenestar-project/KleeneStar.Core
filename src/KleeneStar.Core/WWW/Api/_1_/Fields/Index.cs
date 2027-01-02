using KleeneStar.Core.WebRestApi;
using KleeneStar.Model;
using KleeneStar.Core.WebQuickfilter;
using KleeneStar.Core.WebControl;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WWW.Api._1_.Fields
{
    /// <summary>
    /// Provides CRUD operations for field items via a REST API.
    /// </summary>
    [Cache]
    public sealed class Index : global::KleeneStar.Core.WebRestApi.RestApiCrudClassStructure<Model.Entities.Field>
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
        protected override System.Guid? ClassOf(Model.Entities.Field item)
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
        protected override IEnumerable<Model.Entities.Field> Retrieve(IQuery<Model.Entities.Field> query, IQueryContext context, IRequest request)
        {
            return CoreHub.FieldManager.GetFields(query, context);
        }

        /// <summary>
        /// Retrieves the data required to create a new workspace entity.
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
        protected override IRestApiCrudResultRetrieve RetrieveForClone(IQuery<Model.Entities.Field> query, IRequest request)
        {
            using var context = ModelHub.CreateDbContext();
            var data = CoreHub.FieldManager.GetFields(query, context)
                .FirstOrDefault();

            var newItem = new Model.Entities.Field()
            {
                Name = data.Name + " (Copy)",
                Description = data.Description,
                HelpText = data.HelpText,
                Placeholder = data.Placeholder,
                Icon = data.Icon,
                State = FieldState.Active,
                FieldType = data.FieldType,
                Cardinality = data.Cardinality,
                CardinalityMin = data.CardinalityMin,
                CardinalityMax = data.CardinalityMax,
                CardinalityUnlimited = data.CardinalityUnlimited,
                Wql = data.Wql,
                Options = [.. data.Options ?? []],
                OptionParents = data.OptionParents,
                ReferenceLevels = data.ReferenceLevels,
                ValidationRules = data.ValidationRules != null
                    ? [.. data.ValidationRules]
                    : [],
                DefaultSpec = data.DefaultSpec,
                Required = data.Required,
                Unique = data.Unique,
                Deprecated = data.Deprecated,
                AccessModifier = data.AccessModifier
            };

            return RetrieveForClone(request, newItem);
        }

        /// <summary>
        /// Retrieves a workspace identified by the specified key for update operations.
        /// </summary>
        /// <param name="query">
        /// An object containing the query parameters used to filter and select index items. Cannot 
        /// be null.
        /// </param>
        /// <param name="request">
        /// The request context containing additional information for the retrieval operation.
        /// </param>
        /// <returns>
        /// An object containing the workspace associated with the specified key.
        /// </returns>
        protected override IRestApiCrudResultRetrieve RetrieveForUpdate(IQuery<Model.Entities.Field> query, IRequest request)
        {
            using var context = ModelHub.CreateDbContext();
            var data = CoreHub.FieldManager.GetFields(query, context)
                .FirstOrDefault();

            return RetrieveForUpdate(request, data);
        }

        /// <summary>
        /// Retrieves the workspace entity identified by the specified ID in preparation for deletion.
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
        protected override IRestApiCrudResultRetrieveDelete RetrieveForDelete(IQuery<Model.Entities.Field> query, IRequest request)
        {
            using var context = ModelHub.CreateDbContext();
            var data = CoreHub.FieldManager.GetFields(query, context)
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
        /// The dynamic payload containing updated fields.
        /// </param>
        /// <param name="request">
        /// The HTTP request providing additional context.
        /// </param>
        /// <returns>
        /// An IRestApiValidationResult indicating validation success or errors.
        /// </returns>
        protected override IRestApiValidationResult Validate(Model.Entities.Field existingItem, RestApiCrudFormData payload, IRequest request)
        {
            // the class is a reference the record cannot be stored without. Left to the
            // database it surfaces as a foreign key violation the caller cannot act on, so
            // it is named here instead.
            var result = base.Validate(existingItem, payload, request)
                .ValidateClass(payload, request, existingItem?.ClassId);

            var (wql, sent) = payload.TryRead(nameof(Model.Entities.Field.Wql));
            var classId = existingItem?.ClassId ?? (payload.TryGetGuid(nameof(Model.Entities.Field.ClassId), out var owner) ? owner : Guid.Empty);
            if (sent && !ReferenceFilter.TryValidate(classId, existingItem?.Id, wql, out var error, out var argument))
            {
                result.Add(I18N.Translate(request, "kleenestar.core:field.configure.wql.invalid", argument is null ? error : I18N.Translate(request, error, argument)),
                    nameof(Model.Entities.Field.Wql));
            }

            if (payload.TryRead(nameof(Model.Entities.Field.OptionParents)).Sent)
            {
                var proposed = new Model.Entities.Field { Options = existingItem?.Options ?? [] };
                payload.BindTo(proposed);
                if (!FieldOptionHierarchy.TryRead(proposed, out _))
                {
                    result.Add(I18N.Translate(request, "kleenestar.core:field.configure.options.hierarchy.invalid"),
                        nameof(Model.Entities.Field.Options));
                }
            }

            if (payload.TryGetGuid(nameof(Model.Entities.Field.WorkflowId), out var workflowId) && workflowId != Guid.Empty
                && !MayAssignWorkflow(existingItem, payload, workflowId))
            {
                result.Add(I18N.Translate(request, "kleenestar.core:field.configure.workflow.invalid"),
                    nameof(Model.Entities.Field.WorkflowId));
            }

            var inheritedType = existingItem?.FieldType ?? Model.Entities.FieldType.Text;
            var proposedField = new Model.Entities.Field { FieldType = inheritedType, ReferenceLevels = existingItem?.ReferenceLevels };
            payload.BindTo(proposedField);
            if (proposedField.FieldType == Model.Entities.FieldType.CascadingReference
                && (inheritedType != proposedField.FieldType || payload.TryRead(nameof(Model.Entities.Field.ReferenceLevels)).Sent))
            {
                var levels = CascadingReference.Read(proposedField.ReferenceLevels);
                if (levels.Count == 0)
                {
                    result.Add(I18N.Translate(request, "kleenestar.core:field.configure.referencelevels.invalid"),
                        nameof(Model.Entities.Field.ReferenceLevels));
                }
                else
                {
                    foreach (var level in levels.Where(level => !WqlFilter.TryValidate<Model.Entities.Object>(level.Wql, out _)))
                    {
                        result.Add(I18N.Translate(request, "kleenestar.core:field.configure.referencelevels.filter.invalid", level.Name),
                            nameof(Model.Entities.Field.ReferenceLevels));
                    }
                }
            }

            return result;
        }

        /// <summary>
        /// Determines whether a field may refer to a workflow: an active one of the field's class
        /// or its base classes, or the one the field already holds while it stays in its class.
        /// </summary>
        /// <param name="existingItem">The persisted field, or null for a create.</param>
        /// <param name="payload">The submitted properties, which may name the class.</param>
        /// <param name="workflowId">The submitted workflow.</param>
        /// <returns>True when the reference may be stored.</returns>
        private static bool MayAssignWorkflow(Model.Entities.Field existingItem, RestApiCrudFormData payload, Guid workflowId)
        {
            var classId = payload.TryGetGuid(nameof(Model.Entities.Field.ClassId), out var named) && named != Guid.Empty
                ? named
                : existingItem?.ClassId ?? Guid.Empty;

            if (existingItem?.WorkflowId == workflowId && existingItem.ClassId == classId)
            {
                return true;
            }

            var workflow = CoreHub.WorkflowManager.GetWorkflow(workflowId);

            return workflow is { State: WorkflowState.Active }
                && ClassStructureScope.Resolve(classId, CoreHub.ClassManager.GetClass).ContainsKey(workflow.ClassId);
        }

        /// <summary>
        /// Persists the newly created resource.
        /// Override this method in derived classes to implement the actual
        /// persistence logic and return a result describing the creation.
        /// </summary>
        /// <param name="fieldMap">
        /// The dynamic payload containing the fields required to create the resource.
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
        protected override IRestApiCrudResultCreate Create(RestApiCrudFormData fieldMap, IRequest request, out Model.Entities.Field newItem)
        {
            var id = Guid.NewGuid();
            newItem = new Model.Entities.Field(id)
            {
                Icon = CoreHub.GenerateIcon(id),
                State = FieldState.Active
            };

            fieldMap.BindTo(newItem);
            ApplyCardinality(newItem, fieldMap);

            CoreHub.FieldManager.Add(newItem);

            return new RestApiCrudResultCreate();
        }

        /// <summary>
        /// Creates a new instance by copying data from the specified form fields and 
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
        protected override IRestApiCrudResultCreate Clone(Model.Entities.Field existingItem, RestApiCrudFormData fieldMap, IRequest request, out Model.Entities.Field newItem)
        {
            var id = Guid.NewGuid();
            newItem = new Model.Entities.Field(id)
            {
                Icon = CoreHub.GenerateIcon(id),
                State = FieldState.Active,
                Cardinality = existingItem?.Cardinality ?? FieldCardinality.Single,
                CardinalityMin = existingItem?.CardinalityMin ?? 0,
                CardinalityMax = existingItem?.CardinalityMax ?? 1,
                CardinalityUnlimited = existingItem?.CardinalityUnlimited ?? false
            };

            fieldMap.BindTo(newItem);
            ApplyCardinality(newItem, fieldMap);

            if (!fieldMap.TryRead(nameof(Model.Entities.Field.Wql)).Sent)
            {
                newItem.Wql = existingItem?.Wql;
            }

            if (!fieldMap.TryRead(nameof(Model.Entities.Field.Options)).Sent)
            {
                newItem.Options = [.. existingItem?.Options ?? []];
            }

            if (!fieldMap.TryRead(nameof(Model.Entities.Field.OptionParents)).Sent)
            {
                newItem.OptionParents = existingItem?.OptionParents;
            }

            if (!fieldMap.TryRead(nameof(Model.Entities.Field.ReferenceLevels)).Sent)
            {
                newItem.ReferenceLevels = existingItem?.ReferenceLevels;
            }

            // a copy stays in the class of its original when the payload names none
            newItem.ClassId = newItem.ClassId == Guid.Empty
                ? existingItem?.ClassId ?? Guid.Empty
                : newItem.ClassId;

            CoreHub.FieldManager.Add(newItem);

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
        protected override IRestApiCrudResultUpdate Update(Model.Entities.Field existingItem, RestApiCrudFormData payload, IRequest request)
        {
            var res = base.Update(existingItem, payload, request);

            ApplyCardinality(existingItem, payload);
            CoreHub.FieldManager.Update(existingItem);

            return res;
        }

        /// <summary>
        /// Keeps the persisted selection mode in step with the configuration or a legacy API submission.
        /// </summary>
        /// <param name="field">The field after the submitted properties have been applied.</param>
        /// <param name="payload">The submitted properties, which may omit the cardinality settings.</param>
        private static void ApplyCardinality(Model.Entities.Field field, RestApiCrudFormData payload)
        {
            if (payload.ContainsKey(nameof(Model.Entities.Field.CardinalityMax))
                || payload.ContainsKey(nameof(Model.Entities.Field.CardinalityUnlimited)))
            {
                field.Cardinality = field.CardinalityUnlimited || field.CardinalityMax > 1
                    ? FieldCardinality.Multiple : FieldCardinality.Single;
            }
            else if (payload.ContainsKey(nameof(Model.Entities.Field.Cardinality)))
            {
                if (field.Cardinality == FieldCardinality.Single)
                {
                    field.CardinalityMax = 1;
                    field.CardinalityUnlimited = false;
                }
                else if (field.CardinalityMax <= 1)
                {
                    field.CardinalityUnlimited = true;
                }
            }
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
        protected override IRestApiCrudResultDelete Delete(Model.Entities.Field existingItem, IRequest request)
        {
            CoreHub.FieldManager.Remove(existingItem.Id);

            return base.Delete(existingItem, request);
        }
    }
}
