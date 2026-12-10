using WebExpress.WebCore.WebRestApi;
using KleeneStar.Model;
using System;
using System.Collections.Generic;
using System.Linq;
using KleeneStar.Core.WebRestApi;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WWW.Api._1_.Branding
{
    /// <summary>
    /// Serves the identity of the installation - the title and the icon the application is
    /// presented under - to the settings form and takes its updates.
    /// </summary>
    /// <remarks>
    /// The identity is a singleton, so only the retrieve and update halves of the CRUD contract
    /// are meaningful here. Creating or deleting is left to the inherited implementations, which
    /// the settings form never calls because it addresses the fixed record directly.
    /// </remarks>
    [Cache]
    public sealed class Index : RestApiCrud<Model.Entities.Branding>
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Index()
        {
        }

        /// <summary>
        /// Creates a new instance of an object that implements the IQueryContext interface.
        /// </summary>
        /// <returns>An IQueryContext instance that can be used to execute queries.</returns>
        /// <summary>
        /// Changes the installation's identity, once the caller administers the installation.
        /// </summary>
        /// <remarks>
        /// The record is what the application is presented under and what a visitor who is not
        /// signed in reads on the start page - a write open to anybody is a defacement open to
        /// anybody. The administrators are those of the accounts (<see cref="AccountAuthorization"/>),
        /// the only installation-wide administration there is.
        /// </remarks>
        /// <param name="request">The incoming request.</param>
        /// <returns>The HTTP response.</returns>
        [Method(RequestMethod.PUT)]
        [Method(RequestMethod.PATCH)]
        public override IResponse Update(IRequest request)
        {
            return AccountAuthorization.IsAdministrator(request)
                ? base.Update(request)
                : new ResponseForbidden();
        }

        /// <summary>
        /// Validates the complete request before binding or storing an avatar.
        /// </summary>
        /// <param name="existingItem">The existing record, or null for creation.</param>
        /// <param name="payload">The submitted fields.</param>
        /// <param name="request">The current request.</param>
        /// <returns>The field validation result.</returns>
        protected override IRestApiValidationResult Validate(Model.Entities.Branding existingItem, RestApiCrudFormData payload, IRequest request)
        {
            // without an icon of its own the form was handed the application's icon (see
            // Retrieve); sent back unchanged it means "no change", not "store a copy of it",
            // so the field is taken out of the payload and the default stays a default
            var applicationIcon = existingItem?.Icon is null ? ApplicationIcon()?.Uri?.ToString() : null;
            var (submitted, sent) = payload.TryRead(nameof(Model.Entities.Branding.Icon));

            if (sent && applicationIcon is not null && string.Equals(submitted, applicationIcon, StringComparison.Ordinal))
            {
                payload.Detach(nameof(Model.Entities.Branding.Icon), out _);
            }

            return AvatarStorage.Validate(payload, nameof(Model.Entities.Branding.Icon), base.Validate(existingItem, payload, request), existingItem?.Icon);
        }

        /// <summary>
        /// Returns the icon the application is presented under while the installation chose
        /// none: the one its <c>[Icon]</c> attribute declares.
        /// </summary>
        /// <returns>The icon, or null when the application is not running.</returns>
        private static ImageIcon ApplicationIcon()
        {
            var uri = CoreHub.ApplicationContext?.Icon?.ToUri();

            return uri is null ? null : new ImageIcon(uri);
        }

        /// <summary>
        /// Creates a new instance of an object that implements the IQueryContext interface.
        /// </summary>
        /// <returns>An IQueryContext instance.</returns>
        protected override IQueryContext CreateContext()
        {
            return ModelHub.CreateDbContext();
        }

        /// <summary>
        /// Retrieves the branding records that match the specified query criteria.
        /// </summary>
        /// <param name="query">The query parameters. Cannot be null.</param>
        /// <param name="context">The context in which the query is executed. Cannot be null.</param>
        /// <param name="request">The request that provides the operational context.</param>
        /// <returns>The filtered set of records; may be empty.</returns>
        /// <remarks>
        /// A record without an icon of its own is answered with the application's icon, so the
        /// settings form shows the icon the header shows rather than an empty field. The stored
        /// record is not touched: the answer is a copy, given to reads only - an update loads its
        /// record here as well and must see the stored one - and <see cref="Validate"/> takes
        /// the unchanged icon out of an update again.
        /// </remarks>
        protected override IEnumerable<Model.Entities.Branding> Retrieve(IQuery<Model.Entities.Branding> query, IQueryContext context, IRequest request)
        {
            var records = CoreHub.BrandingManager.GetBrandings(query, context);

            return request?.Method is RequestMethod.GET or RequestMethod.HEAD
                ? records.Select(WithApplicationIcon)
                : records;
        }

        /// <summary>
        /// Retrieves the branding in preparation for an update: the values the settings form
        /// is filled with.
        /// </summary>
        /// <param name="query">The query parameters. Cannot be null.</param>
        /// <param name="request">The request context.</param>
        /// <returns>An object containing the branding.</returns>
        protected override IRestApiCrudResultRetrieve RetrieveForUpdate(IQuery<Model.Entities.Branding> query, IRequest request)
        {
            // the record is the singleton the manager already holds, so the query is not applied
            // here and a fresh installation yields the empty default rather than nothing; the
            // form shows the application's icon while the installation chose none
            return RetrieveForUpdate(request, WithApplicationIcon(CoreHub.BrandingManager.GetBranding()));
        }

        /// <summary>
        /// Answers a record without an icon of its own with the application's icon.
        /// </summary>
        /// <remarks>
        /// The answer is a copy: the record may be the instance the manager caches, which a
        /// reader must not change.
        /// </remarks>
        /// <param name="branding">The stored record.</param>
        /// <returns>The record itself, or a copy carrying the application's icon.</returns>
        private static Model.Entities.Branding WithApplicationIcon(Model.Entities.Branding branding)
        {
            var applicationIcon = branding?.Icon is null ? ApplicationIcon() : null;

            return applicationIcon is null
                ? branding
                : new Model.Entities.Branding(branding.Id)
                {
                    RawId = branding.RawId,
                    Title = branding.Title,
                    Icon = applicationIcon,
                    WelcomeText = branding.WelcomeText
                };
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
        protected override string StoreImage(Model.Entities.Branding item, string field, RestApiAvatarUpload image, IRequest request)
        {
            return AvatarStorage.Store(item is null ? null : Model.Entities.Branding.SingletonId, image, request);
        }

        /// <summary>
        /// Removes the stored pictures when an update empties the picture (<see cref="AvatarStorage.Remove"/>).
        /// </summary>
        /// <param name="item">The persisted record; the source on a clone, null on a create.</param>
        /// <param name="field">The property whose picture is removed.</param>
        /// <param name="request">The HTTP request.</param>
        protected override void RemoveImage(Model.Entities.Branding item, string field, IRequest request)
        {
            AvatarStorage.Remove(item is null ? null : Model.Entities.Branding.SingletonId, request);
        }

        /// <summary>
        /// Persists the edited branding and applies it to the running application.
        /// </summary>
        /// <param name="existingItem">The currently persisted branding.</param>
        /// <param name="payload">The dynamic payload containing the edited branding.</param>
        /// <param name="request">The HTTP request providing additional context.</param>
        /// <returns>A result object containing information about the update operation.</returns>
        protected override IRestApiCrudResultUpdate Update(Model.Entities.Branding existingItem, RestApiCrudFormData payload, IRequest request)
        {
            // an emptied icon binds null; the application then shows the icon its [Icon] attribute declares
            var res = base.Update(existingItem, payload, request);

            CoreHub.BrandingManager.Update(existingItem);

            return res;
        }
    }
}
