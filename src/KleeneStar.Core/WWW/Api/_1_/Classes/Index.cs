using KleeneStar.Core.WebManager;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using KleeneStar.Core.WebPermissions;
using KleeneStar.Core.WebRestApi;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebParameter;
using WebExpress.WebCore.WebRestApi;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WWW.Api._1_.Classes
{
    /// <summary>
    /// Provides CRUD operations for class items via a REST API.
    /// </summary>
    [Cache]
    public sealed class Index : RestApiCrudClassStructure<Model.Entities.Class>
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Index()
        {
        }

        /// <summary>
        /// Returns the class a record belongs to - here, the class itself.
        /// </summary>
        /// <param name="item">The class.</param>
        /// <returns>The class id.</returns>
        protected override Guid? ClassOf(Model.Entities.Class item)
        {
            return item?.Id;
        }

        /// <summary>
        /// Returns the permission required on the original class for the requested operation.
        /// </summary>
        /// <param name="mode">The operation requested for the class.</param>
        /// <returns>The permission for cloning, deleting or editing the class.</returns>
        protected override Type PermissionFor(RestApiCrudMode mode)
        {
            return mode switch
            {
                RestApiCrudMode.Clone => typeof(ClassClonePermission),
                RestApiCrudMode.Delete => typeof(ClassDeletePermission),
                _ => base.PermissionFor(mode)
            };
        }

        /// <summary>
        /// A class is created beneath a workspace, so creating one is judged on the workspace
        /// the payload names (<c>WorkspaceId</c>): only its administrators add classes to it.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns><see langword="true"/> when the class may be created.</returns>
        protected override bool MayCreate(IRequest request)
        {
            return ContentAuthorization.MayAdministerWorkspace(ContentAuthorization.ReadPayloadGuid(request, "workspaceid"), request);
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
        protected override IEnumerable<Model.Entities.Class> Retrieve(IQuery<Model.Entities.Class> query, IQueryContext context, IRequest request)
        {
            return CoreHub.ClassManager.GetClasses(query, context);
        }

        /// <summary>
        /// Retrieves the data required to create a new class entity.
        /// </summary>
        /// <param name="request">
        /// The request context containing parameters and metadata for the retrieval operation.
        /// </param>
        /// <returns>
        /// An object containing the information necessary to initialize a new class for creation.
        /// </returns>
        protected override IRestApiCrudResultRetrieve RetrieveForCreate(IRequest request)
        {
            // the base answer, not this method again: the override used to call itself and
            // overflowed the stack on the first create-mode load
            return base.RetrieveForCreate(request);
        }

        /// <summary>
        /// Retrieves a result object containing default values and metadata for 
        /// cloning a item.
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
        protected override IRestApiCrudResultRetrieve RetrieveForClone(IQuery<Model.Entities.Class> query, IRequest request)
        {
            using var context = ModelHub.CreateDbContext();
            var data = CoreHub.ClassManager.GetClasses(query, context)
                .FirstOrDefault();

            var newItem = new Model.Entities.Class()
            {
                Name = data.Name + " (Copy)",
                Description = data.Description,
                Icon = data.Icon,
                State = ClassState.Active,
                IsAbstract = data.IsAbstract,
                Sealed = data.Sealed,
                InheritedId = data.InheritedId,
                ParentId = data.ParentId,
                AllowedChildren = data.AllowedChildren,
                AccessModifier = data.AccessModifier,
                Kind = data.Kind,
                Renderer = data.Renderer,

                // a copy follows the blueprint its original follows - it is the same structure -
                // but is not a blueprint itself, which is a decision of its own
                BlueprintId = data.BlueprintId
            };

            return WithoutAllowedChildEntities(RetrieveForClone(request, newItem));
        }

        /// <summary>
        /// Retrieves a class identified by the specified key for update operations.
        /// </summary>
        /// <param name="query">
        /// An object containing the query parameters used to filter and select index items. Cannot 
        /// be null.
        /// </param>
        /// <param name="request">
        /// The request context containing additional information for the retrieval operation.
        /// </param>
        /// <returns>
        /// An object containing the class associated with the specified key.
        /// </returns>
        protected override IRestApiCrudResultRetrieve RetrieveForUpdate(IQuery<Model.Entities.Class> query, IRequest request)
        {
            using var context = ModelHub.CreateDbContext();
            var data = CoreHub.ClassManager.GetClasses(query, context)
                .FirstOrDefault();

            return WithoutAllowedChildEntities(RetrieveForUpdate(request, data));
        }

        /// <summary>
        /// Returns the allowed child identifiers without serializing the class navigation.
        /// </summary>
        /// <param name="result">The data prepared for the class dialog.</param>
        /// <returns>The dialog data with the navigation removed.</returns>
        private static IRestApiCrudResultRetrieve WithoutAllowedChildEntities(IRestApiCrudResultRetrieve result)
        {
            if (result.Data is IDictionary<string, object> fields)
            {
                fields.Remove(nameof(Model.Entities.Class.AllowedChildren));
            }

            return result;
        }

        /// <summary>
        /// Retrieves the class entity identified by the specified ID in preparation for deletion.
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
        /// An object containing the class entity and related information required 
        /// for the delete operation.
        /// </returns>
        protected override IRestApiCrudResultRetrieveDelete RetrieveForDelete(IQuery<Model.Entities.Class> query, IRequest request)
        {
            using var context = ModelHub.CreateDbContext();
            var data = CoreHub.ClassManager.GetClasses(query, context)
                .FirstOrDefault();

            return RetrieveForDelete(request, data, data?.Id.ToString());
        }

        /// <summary>
        /// Validate the data for create or update operations. When creating, existingItem will 
        /// be null and proposedItem contains the values to create. When updating, existingItem 
        /// is the currently persisted entity and proposedItem contains the incoming values to 
        /// validate.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The name is demanded on a create whether the payload mentions it or not, and
        /// refused when another class of the same workspace already carries it. The
        /// availability endpoint (<see cref="_workspacekey_.UniqueName"/>) serves the form
        /// while it is being filled in; it is advice, not a gate, and every caller that is not
        /// the form skips it. A name is unique <b>per workspace</b>: the relation types hold
        /// their accepted classes by name, and that name has to be unambiguous where it is
        /// resolved, which is among the classes of one workspace - two workspaces may both
        /// have an <c>Invoice</c>.
        /// </para>
        /// <para>
        /// A create also needs the workspace the class is filed in. The add form carries it in
        /// a hidden input; a caller that leaves it out is told so here rather than by the
        /// foreign key, which used to answer with a bare <em>error creating resource</em>. A
        /// clone takes the workspace of its original, so it need not say.
        /// </para>
        /// </remarks>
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
        protected override IRestApiValidationResult Validate(Model.Entities.Class existingItem, RestApiCrudFormData payload, IRequest request)
        {
            var result = AvatarStorage.Validate(payload, nameof(Model.Entities.Class.Icon), base.Validate(existingItem, payload, request), existingItem?.Icon);
            var creating = existingItem is null;
            var cloning = IsClone(request);

            var (workspace, workspaceSent) = payload.TryRead(nameof(Model.Entities.Class.WorkspaceId));
            var (name, nameSent) = payload.TryRead(nameof(Model.Entities.Class.Name));

            // the stored workspace defines the permission chain for edits and clones
            Guid.TryParse(workspace, out var submittedId);
            var workspaceId = existingItem?.WorkspaceId ?? submittedId;

            if (creating && workspaceId == Guid.Empty)
            {
                result.Add(Translate(request, "kleenestar.core:class.workspace.validation.required"), nameof(Model.Entities.Class.WorkspaceId));
            }
            else if (!creating && workspaceSent && submittedId != workspaceId)
            {
                result.Add(Translate(request, "kleenestar.core:class.workspace.validation.fixed"), nameof(Model.Entities.Class.WorkspaceId));
            }

            if (creating || cloning || nameSent)
            {
                ValidateName(result, name, nameSent, existingItem, workspaceId, cloning, request);
            }

            var (submitted, rendererSent) = payload.TryRead(nameof(Model.Entities.Class.Renderer));
            var (kind, kindSent) = payload.TryRead(nameof(Model.Entities.Class.Kind));

            // a field the payload does not carry is unchanged, so each side of the pairing is
            // taken from the payload where it is there and from the persisted class where it
            // is not. Both are checked, not just a submitted renderer: moving a class to a
            // kind that does not offer the renderer it already names produces exactly the
            // pairing the gate exists to keep out, and the dialogs send both fields anyway
            if (rendererSent || kindSent)
            {
                ValidateRenderer
                (
                    result,
                    kindSent ? kind : existingItem?.Kind,
                    global::KleeneStar.Core.WebManager.ObjectRendererManager.Unwrap(rendererSent ? submitted : existingItem?.Renderer),
                    request
                );
            }

            ValidateInheritance(result, payload, existingItem, workspaceId, cloning, request);
            ValidateBlueprint(result, payload, existingItem, request);

            return result;
        }

        /// <summary>
        /// Verifies the proposed base chain and preserves the inheritance of existing derived classes.
        /// </summary>
        /// <remarks>
        /// A new class and a changed base must form a complete chain. An edit that keeps the base
        /// may not shorten the chain the class resolves today, so a rename or archive of a class
        /// with an incomplete stored chain is not refused over it. A change of the modifier or
        /// the sealed flag is checked against every class that derives from the class, directly
        /// or through other classes.
        /// </remarks>
        /// <param name="result">The validation result receiving any refusals.</param>
        /// <param name="payload">The submitted class properties.</param>
        /// <param name="existing">The stored class or clone source, if any.</param>
        /// <param name="workspaceId">The workspace receiving the class.</param>
        /// <param name="cloning">Whether the request creates a copy.</param>
        /// <param name="request">The request providing the language of the refusal.</param>
        private static void ValidateInheritance(IRestApiValidationResult result, RestApiCrudFormData payload,
            Model.Entities.Class existing, Guid workspaceId, bool cloning, IRequest request)
        {
            var creating = existing is null || cloning;
            var proposed = new Model.Entities.Class(creating ? Guid.NewGuid() : existing.Id)
            {
                Name = existing?.Name,
                AccessModifier = existing?.AccessModifier ?? Model.Entities.AccessModifier.Private,
                InheritedId = existing?.InheritedId,
                Sealed = existing?.Sealed ?? false
            };
            payload.BindTo(proposed);
            proposed.WorkspaceId = workspaceId;
            AdoptBaseModifier(payload, proposed);

            var baseId = proposed.InheritedId is Guid id && id != Guid.Empty ? id : (Guid?)null;
            var baseChanged = creating || baseId != (existing.InheritedId is Guid stored && stored != Guid.Empty ? stored : null);
            var modifierChanged = !creating && proposed.AccessModifier != existing.AccessModifier;
            var sealedChanged = !creating && proposed.Sealed != existing.Sealed;

            if (baseChanged || modifierChanged)
            {
                var chain = ClassInheritance.Resolve(proposed, CoreHub.ClassManager.GetClass, out var complete, out var refusal, out var refused);
                var shortened = !baseChanged
                    && chain.Count < ClassInheritance.Resolve(existing, CoreHub.ClassManager.GetClass, out _).Count;

                if (baseChanged && baseId is Guid chosen && chain.TryGetValue(chosen, out var @base)
                    && !WebPermission.ContentVisibility.MayRead(@base.WorkspaceId))
                {
                    // a base the caller cannot read is answered like one that does not exist
                    result.Add(Translate(request, ClassInheritance.Missing), nameof(Model.Entities.Class.InheritedId));
                    return;
                }

                if ((baseChanged && !complete) || shortened)
                {
                    var field = refusal == ClassInheritance.Broader
                        ? nameof(Model.Entities.Class.AccessModifier)
                        : nameof(Model.Entities.Class.InheritedId);
                    var message = refusal == ClassInheritance.Missing || refused is null
                        ? Translate(request, ClassInheritance.Missing)
                        : Translate(request, refusal, refused.Name);
                    result.Add(message, field);
                    return;
                }
            }

            if (!modifierChanged && !sealedChanged)
            {
                return;
            }

            // a grandchild in another workspace is judged against every class of its chain, so
            // narrowing or sealing a class is checked for every descendant, not only the children
            Model.Entities.Class resolve(Guid classId) => classId == proposed.Id ? proposed : CoreHub.ClassManager.GetClass(classId);
            foreach (var descendant in ClassInheritance.Descendants(proposed.Id))
            {
                var before = ClassInheritance.Resolve(descendant, CoreHub.ClassManager.GetClass, out _).Count;
                if (ClassInheritance.Resolve(descendant, resolve, out _).Count < before)
                {
                    result.Add(Translate(request, "kleenestar.core:class.derived.validation.conflict", descendant.Name),
                        sealedChanged && !modifierChanged ? nameof(Model.Entities.Class.Sealed) : nameof(Model.Entities.Class.AccessModifier));
                    return;
                }
            }
        }

        /// <summary>
        /// Gives a class whose access modifier was left empty the modifier of its base, so a
        /// derived class is not made more visible than its base by default.
        /// </summary>
        /// <remarks>
        /// The selection's empty entry binds as <see cref="Model.Entities.AccessModifier.Public"/>
        /// (<c>AccessModifierConverter</c>). Below a less visible base that would be refused as
        /// broader, so an empty choice takes the base's modifier instead. A modifier the payload
        /// names, and one it does not send at all, are kept.
        /// </remarks>
        /// <param name="payload">The submitted class properties.</param>
        /// <param name="item">The class the payload was bound to.</param>
        private static void AdoptBaseModifier(RestApiCrudFormData payload, Model.Entities.Class item)
        {
            var (modifier, sent) = payload.TryRead(nameof(Model.Entities.Class.AccessModifier));
            if (!sent || !string.IsNullOrWhiteSpace(modifier)
                || item.InheritedId is not Guid baseId || baseId == Guid.Empty
                || CoreHub.ClassManager.GetClass(baseId) is not { } @base)
            {
                return;
            }

            if (ClassInheritance.Breadth(item.AccessModifier) > ClassInheritance.Breadth(@base.AccessModifier))
            {
                item.AccessModifier = @base.AccessModifier;
            }
        }

        /// <summary>
        /// Validates the blueprint a class follows and whether it is a blueprint itself.
        /// </summary>
        /// <remarks>
        /// A class follows a class marked as blueprint, and only one in a workspace the caller may
        /// read: the structure is copied into the follower, so following a blueprint would
        /// otherwise disclose a structure the caller cannot see. A blueprint follows nothing -
        /// chains would make a change travel through classes whose administrators never agreed to
        /// pass it on - and a class does not follow itself.
        /// </remarks>
        /// <param name="result">The validation result to add to.</param>
        /// <param name="payload">The payload.</param>
        /// <param name="existingItem">The class being edited, or null while one is created.</param>
        /// <param name="request">The request.</param>
        private static void ValidateBlueprint(IRestApiValidationResult result, RestApiCrudFormData payload, Model.Entities.Class existingItem, IRequest request)
        {
            var blueprintSent = payload.TryGetGuidReference(nameof(Model.Entities.Class.BlueprintId), out var submittedBlueprint);
            var blueprintId = blueprintSent ? submittedBlueprint : existingItem?.BlueprintId;
            var (flag, flagSent) = payload.TryRead(nameof(Model.Entities.Class.IsBlueprint));
            var isBlueprint = flagSent
                ? string.Equals(flag, bool.TrueString, StringComparison.OrdinalIgnoreCase)
                : existingItem?.IsBlueprint == true;

            if (blueprintId is not Guid id)
            {
                return;
            }

            var blueprint = CoreHub.ClassManager.GetClass(id);

            if (blueprint is null
                || !blueprint.IsBlueprint
                || blueprint.Id == existingItem?.Id
                || blueprint.BlueprintId is not null
                || isBlueprint
                || !WebPermission.ContentVisibility.MayRead(blueprint.WorkspaceId))
            {
                result.Add(Translate(request, "kleenestar.core:class.blueprint.invalid"), nameof(Model.Entities.Class.BlueprintId));
            }
        }

        /// <summary>
        /// Checks the submitted name: present, and not carried by another class of the same
        /// workspace.
        /// </summary>
        /// <param name="result">The result the errors are collected in.</param>
        /// <param name="name">The submitted name.</param>
        /// <param name="sent">Whether the payload carried the field at all.</param>
        /// <param name="existingItem">The persisted class on an update or a clone, otherwise null.</param>
        /// <param name="workspaceId">The workspace the class will belong to.</param>
        /// <param name="cloning">Whether the request clones <paramref name="existingItem"/>.</param>
        /// <param name="request">The request, for the culture the messages are written in.</param>
        private static void ValidateName(IRestApiValidationResult result, string name, bool sent, Model.Entities.Class existingItem, Guid workspaceId, bool cloning, IRequest request)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                // a field the payload carried has already been reported blank by the entity's
                // own ValidateRequired; saying it twice reads as two separate faults
                if (!sent)
                {
                    result.Add(Translate(request, "kleenestar.core:class.name.validation.required"), nameof(Model.Entities.Class.Name));
                }

                return;
            }

            // a create without a workspace is refused for that reason already; checking the
            // name against nowhere would only add a second, misleading complaint
            if (workspaceId == Guid.Empty)
            {
                return;
            }

            // the class being edited never counts against itself; a clone is a new class and
            // competes with every one there is, its original included
            var self = existingItem is not null && !cloning
                ? existingItem.Id
                : Guid.Empty;

            if (!_workspacekey_.UniqueName.IsAvailable(workspaceId, name, self))
            {
                result.Add(Translate(request, "kleenestar.core:class.name.validation.taken"), nameof(Model.Entities.Class.Name));
            }
        }

        /// <summary>
        /// Tells a clone request from an update: both carry an existing item, but only the
        /// clone addresses it through the id query parameter of a POST.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns><see langword="true"/> for a clone.</returns>
        private static bool IsClone(IRequest request)
        {
            return request?.Method == RequestMethod.POST
                && !string.IsNullOrWhiteSpace(request.GetParameter<ParameterId>()?.Value);
        }

        /// <summary>
        /// Checks the renderer the class will carry against the object type it will carry. An
        /// unset renderer is always accepted - it is the class saying "follow the object
        /// type" - and so is one the type offers; anything else is refused, naming what the
        /// type does offer, because a renderer no fragment is gated on would leave the object
        /// with no reading view at all.
        /// </summary>
        /// <remarks>
        /// Either half may be the reason a pairing is refused, because either half may be the
        /// one moving: naming the mask on a class of the blog type is the same fault as moving
        /// a form-rendered class to the blog type, and both are answered with the renderers
        /// that type does offer.
        /// </remarks>
        /// <param name="result">The result the errors are collected in.</param>
        /// <param name="kind">The object-kind key the class will carry.</param>
        /// <param name="renderer">The renderer key the class will carry.</param>
        /// <param name="request">The request, for the culture the message is written in.</param>
        private static void ValidateRenderer(IRestApiValidationResult result, string kind, string renderer, IRequest request)
        {
            if (global::KleeneStar.Core.CoreHub.ObjectRendererManager.IsOffered(kind, renderer))
            {
                return;
            }

            var offered = string.Join
            (
                ", ",
                global::KleeneStar.Core.CoreHub.ObjectRendererManager.GetRenderers(kind)
                    .Select(x => Translate(request, x.Label))
            );

            result.Add
            (
                string.Format(Translate(request, "kleenestar.core:class.renderer.validation.unsupported"), offered),
                nameof(Model.Entities.Class.Renderer)
            );
        }

        /// <summary>
        /// Translates a key in the language of the request.
        /// </summary>
        /// <param name="request">The request carrying the culture, or null.</param>
        /// <param name="key">The internationalization key.</param>
        /// <returns>The translated text.</returns>
        private static string Translate(IRequest request, string key)
        {
            return request is null ? I18N.Translate(key) : I18N.Translate(request, key);
        }

        /// <summary>
        /// Translates a message with arguments into the language of the request.
        /// </summary>
        /// <param name="request">The request, or null outside of one.</param>
        /// <param name="key">The internationalization key.</param>
        /// <param name="args">The values the message names.</param>
        /// <returns>The translated message.</returns>
        private static string Translate(IRequest request, string key, params object[] args)
        {
            return request is null ? I18N.Translate(key, args) : I18N.Translate(request, key, args);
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
        protected override IRestApiCrudResultCreate Create(RestApiCrudFormData fieldMap, IRequest request, out Model.Entities.Class newItem)
        {
            var id = Guid.NewGuid();
            newItem = new Model.Entities.Class(id)
            {
                Icon = CoreHub.GenerateIcon(id),
                State = ClassState.Active
            };

            fieldMap.BindTo(newItem);
            AdoptBaseModifier(fieldMap, newItem);
            newItem.AllowedChildren = ResolveAllowedChildren(fieldMap, newItem.WorkspaceId) ?? [];

            // an inline picture of the dialog is stored under the new id
            newItem.Icon = AvatarStorage.Adopt(id, newItem.Icon, () => CoreHub.GenerateIcon(id));

            // the picker's 'follow the object type' entry travels as a token because an option
            // cannot carry an empty value; it becomes the unset state here, before persistence
            newItem.Renderer = global::KleeneStar.Core.WebManager.ObjectRendererManager.Unwrap(newItem.Renderer);

            CoreHub.ClassManager.Add(newItem);

            return new RestApiCrudResultCreate();
        }

        /// <summary>
        /// Creates a new instance by cloning data from the specified form fields and 
        /// adds it to the class manager.
        /// </summary>
        /// <param name="existingItem">
        /// The existing item to use as a reference for the clone operation. This parameter 
        /// is not modified.
        /// </param>
        /// <param name="fieldMap">
        /// The form data containing field values to bind to the new instance. Cannot be null.
        /// </param>
        /// <param name="request">
        /// The current request context for the operation. Provides additional information or 
        /// services required during cloning.
        /// </param>
        /// <param name="newItem">
        /// When this method returns, contains the newly created instance populated 
        /// with the provided form data.
        /// </param>
        /// <returns>
        /// A result object indicating the outcome of the create operation.
        /// </returns>
        protected override IRestApiCrudResultCreate Clone(Model.Entities.Class existingItem, RestApiCrudFormData fieldMap, IRequest request, out Model.Entities.Class newItem)
        {
            var id = Guid.NewGuid();
            newItem = new Model.Entities.Class(id)
            {
                Icon = CoreHub.GenerateIcon(id),
                State = ClassState.Active,
                AccessModifier = existingItem.AccessModifier,
                InheritedId = existingItem.InheritedId,
                Sealed = existingItem.Sealed
            };

            fieldMap.BindTo(newItem);
            AdoptBaseModifier(fieldMap, newItem);

            // an inline picture of the dialog is stored under the new id
            newItem.Icon = AvatarStorage.Adopt(id, newItem.Icon, () => CoreHub.GenerateIcon(id));

            newItem.Renderer = global::KleeneStar.Core.WebManager.ObjectRendererManager.Unwrap(newItem.Renderer);

            newItem.WorkspaceId = existingItem.WorkspaceId;
            newItem.AllowedChildren = ResolveAllowedChildren(fieldMap, newItem.WorkspaceId, existingItem.AllowedChildren, cloning: true) ?? [];
            CoreHub.ClassManager.Add(newItem);

            return new RestApiCrudResultCreate();
        }

        /// <summary>
        /// Gets the image formats the avatar dialog may send (<see cref="AvatarStorage.Options"/>).
        /// </summary>
        protected override RestApiAvatarUploadOptions ImageOptions => AvatarStorage.Options;

        /// <summary>
        /// Stores the picture an update sends in the icons directory (<see cref="AvatarStorage.Store"/>).
        /// </summary>
        /// <param name="item">The persisted record; the source on a clone, null on a create.</param>
        /// <param name="field">The property the picture belongs to.</param>
        /// <param name="image">The decoded and checked picture.</param>
        /// <param name="request">The HTTP request.</param>
        /// <returns>The address of the stored picture, or null when nothing was stored.</returns>
        protected override string StoreImage(Model.Entities.Class item, string field, RestApiAvatarUpload image, IRequest request)
        {
            return AvatarStorage.Store(item?.Id, image, request);
        }

        /// <summary>
        /// Removes the stored pictures when an update empties the picture (<see cref="AvatarStorage.Remove"/>).
        /// </summary>
        /// <param name="item">The persisted record; the source on a clone, null on a create.</param>
        /// <param name="field">The property whose picture is removed.</param>
        /// <param name="request">The HTTP request.</param>
        protected override void RemoveImage(Model.Entities.Class item, string field, IRequest request)
        {
            AvatarStorage.Remove(item?.Id, request);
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
        protected override IRestApiCrudResultUpdate Update(Model.Entities.Class existingItem, RestApiCrudFormData payload, IRequest request)
        {
            payload.Detach(nameof(Model.Entities.Class.WorkspaceId), out _);
            var allowedChildren = ResolveAllowedChildren(payload, existingItem.WorkspaceId, existingItem.AllowedChildren);
            var res = base.Update(existingItem, payload, request);
            AdoptBaseModifier(payload, existingItem);
            if (allowedChildren is not null)
            {
                existingItem.AllowedChildren = allowedChildren;
            }

            existingItem.Renderer = global::KleeneStar.Core.WebManager.ObjectRendererManager.Unwrap(existingItem.Renderer);

            // an emptied picture binds null; the record then carries its generated icon
            existingItem.Icon ??= CoreHub.GenerateIcon(existingItem.Id);

            CoreHub.ClassManager.Update(existingItem, allowedChildren is not null);

            return res;
        }

        /// <summary>
        /// Resolves submitted child identifiers against the same scope as the class picker.
        /// </summary>
        /// <param name="payload">The submitted form fields.</param>
        /// <param name="workspaceId">The workspace of the class being written.</param>
        /// <param name="existing">The stored child relationships, if available.</param>
        /// <param name="cloning">Whether the stored relationships come from a different class.</param>
        /// <returns>The relationships to store, or null when an update omits the field.</returns>
        private static List<Model.Entities.Class> ResolveAllowedChildren(RestApiCrudFormData payload, Guid workspaceId,
            List<Model.Entities.Class> existing = null, bool cloning = false)
        {
            // the previous tag field cannot bind entity navigations
            payload.Detach(nameof(Model.Entities.Class.AllowedChildren), out _);
            var submitted = payload.Detach(nameof(Model.Entities.Class.AllowedChildIds), out var raw);
            if (!submitted && !cloning)
            {
                return null;
            }

            var ids = submitted
                ? (List<Guid>)new Model.Converters.GuidListConverter().FromRaw(raw, typeof(List<Guid>))
                : existing?.Select(x => x.Id).ToList() ?? [];
            var candidates = ids.Concat(existing?.Select(x => x.Id) ?? []).Distinct().ToList();
            var query = new Query<Model.Entities.Class>().Where(x => candidates.Contains(x.Id));
            using var context = ModelHub.CreateDbContext();
            var eligible = ClassWorkspaceSelection.GetClasses(query, context, CoreHub.WorkspaceManager.GetWorkspace(workspaceId), true)
                .ToDictionary(x => x.Id);
            var children = ids.Where(eligible.ContainsKey).Select(id => eligible[id]).ToList();

            if (!cloning && existing is not null)
            {
                // retain stored links that the current selection cannot display or remove
                children.AddRange(existing.Where(x => !eligible.ContainsKey(x.Id)));
            }

            return children;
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
        protected override IRestApiCrudResultDelete Delete(Model.Entities.Class existingItem, IRequest request)
        {
            CoreHub.ClassManager.Remove(existingItem.Id);

            return base.Delete(existingItem, request);
        }
    }
}
