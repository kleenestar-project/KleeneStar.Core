using KleeneStar.Core.WebFragment.Profile;
using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model;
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
using WebExpress.WebUI.WebControl;

namespace KleeneStar.Core.WWW.Api._1_.Profile
{
    /// <summary>
    /// Serves the profile settings of the calling identity to the forms on the profile pages
    /// and takes their updates.
    /// </summary>
    /// <remarks>
    /// The endpoint is deliberately narrower than <see cref="Identities.Index"/>: every read
    /// and every write is confined to the identity the request is served for, so a caller who
    /// passes somebody else's id gets nothing rather than a foreign account to edit. Creating
    /// and deleting are not part of the contract — an account is created and removed through
    /// the identity administration, not through its own profile.
    /// </remarks>
    [Cache]
    public sealed class Index : RestApiCrud<Model.Entities.Identity>
    {
        /// <summary>
        /// Names the international number exchanged with the profile phone control.
        /// </summary>
        internal const string PhoneNumberField = "PhoneNumber";

        /// <summary>
        /// The identity fields the profile forms own, keyed the way the payload names them
        /// (lower case). Anything outside this set is ignored on update.
        /// </summary>
        private static readonly HashSet<string> EditableFields = new(StringComparer.OrdinalIgnoreCase)
        {
            // profile page
            nameof(Model.Entities.Identity.Name),
            nameof(Model.Entities.Identity.Avatar),
            nameof(Model.Entities.Identity.Bio),
            nameof(Model.Entities.Identity.PhoneCountry),
            nameof(Model.Entities.Identity.Phone),
            nameof(Model.Entities.Identity.Website),
            nameof(Model.Entities.Identity.Location),
            nameof(Model.Entities.Identity.Position),

            // regional preferences
            nameof(Model.Entities.Identity.Language),
            nameof(Model.Entities.Identity.TimeZone),
            nameof(Model.Entities.Identity.DateFormat),
            nameof(Model.Entities.Identity.WeekStart),

            // tenant information editable by the caller
            nameof(Model.Entities.Identity.Department),
            nameof(Model.Entities.Identity.CostCenter),
            nameof(Model.Entities.Identity.DeputyId)
        };

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Index()
        {
        }

        /// <summary>
        /// Refuses account creation through the profile endpoint.
        /// </summary>
        /// <param name="request">The incoming request.</param>
        /// <returns>A forbidden response.</returns>
        [Method(RequestMethod.POST)]
        public override IResponse Create(IRequest request)
        {
            return new ResponseForbidden();
        }

        /// <summary>
        /// Validates the complete request before binding or storing an avatar.
        /// </summary>
        /// <param name="existingItem">The existing record, or null for creation.</param>
        /// <param name="payload">The submitted fields.</param>
        /// <param name="request">The current request.</param>
        /// <returns>The field validation result.</returns>
        protected override IRestApiValidationResult Validate(Model.Entities.Identity existingItem, RestApiCrudFormData payload, IRequest request)
        {
            var result = base.Validate(existingItem, payload, request);
            if (!payload.Keys.Any(EditableFields.Contains) && !payload.ContainsKey(PhoneNumberField)
                && !HasNotificationSettings(payload) && !payload.ContainsKey(StartPagePreference.Field))
            {
                return result.Add(I18N.Translate(request, "kleenestar.core:profile.fields.missing"), null);
            }

            var phone = payload.TryRead<string>(PhoneNumberField);
            if (phone.State == RestApiFormFieldState.Invalid
                || (phone.State == RestApiFormFieldState.Valid && !PhoneCatalog.IsValid(phone.Value)))
            {
                result.Add(I18N.Translate(request, "webexpress.webui:form.inputphone.validation.invalid"), PhoneNumberField);
            }

            var name = payload.TryRead<string>(nameof(Model.Entities.Identity.Name));
            if (name.State is RestApiFormFieldState.Empty or RestApiFormFieldState.Invalid)
            {
                result.Add(I18N.Translate(request, "kleenestar.core:profile.name.required"), nameof(Model.Entities.Identity.Name));
            }

            var deputy = payload.ReadOptionalGuid(nameof(Model.Entities.Identity.DeputyId));
            if (deputy.State == RestApiFormFieldState.Invalid
                || (deputy.Value is Guid id && !Deputy.IsEligible(existingItem, CoreHub.IdentityManager.GetIdentity(id))))
            {
                result.Add(I18N.Translate(request, "kleenestar.core:profile.tenant.deputy.invalid"), nameof(Model.Entities.Identity.DeputyId));
            }

            CheckChoice(payload, nameof(Model.Entities.Identity.Language), ProfileRegionalFormats.Languages.Select(x => x.Country), result, request);
            CheckChoice(payload, nameof(Model.Entities.Identity.TimeZone), ProfileRegionalFormats.TimeZones.Select(x => x.Id), result, request);
            CheckChoice(payload, nameof(Model.Entities.Identity.DateFormat), ProfileRegionalFormats.DatePatterns, result, request);
            CheckChoice(payload, nameof(Model.Entities.Identity.WeekStart), Enum.GetValues<WeekStart>().Select(x => x.Id().ToString()), result, request, false);
            CheckChoice(payload, NotificationPreferences.Field, [NotificationPreferences.All, NotificationPreferences.Center], result, request, false);

            foreach (var field in NotificationPreferences.Defaults.Keys)
            {
                if (payload.TryRead<bool>(field).State is RestApiFormFieldState.Invalid or RestApiFormFieldState.Empty)
                {
                    result.Add(I18N.Translate(request, "kleenestar.core:profile.appearance.unoffered"), field);
                }
            }

            if (payload.ContainsKey(StartPagePreference.Field))
            {
                var startPage = payload.ReadOptionalGuid(StartPagePreference.Field);
                if (startPage.State == RestApiFormFieldState.Invalid
                    || (startPage.Value is Guid workspaceId && workspaceId != StartPagePreference.BuiltIn
                        && !StartPagePreference.IsEligible(CoreHub.WorkspaceManager.GetWorkspace(workspaceId))))
                {
                    result.Add(I18N.Translate(request, "kleenestar.core:profile.appearance.unoffered"), StartPagePreference.Field);
                }
            }

            return AvatarStorage.Validate(payload, nameof(Model.Entities.Identity.Avatar), result, existingItem?.Avatar);
        }

        /// <summary>
        /// Checks whether the request contains at least one notification preference.
        /// </summary>
        /// <param name="payload">The submitted profile fields.</param>
        /// <returns>True when the delivery mode or a channel is present.</returns>
        private static bool HasNotificationSettings(RestApiCrudFormData payload)
        {
            return payload.ContainsKey(NotificationPreferences.Field) || NotificationPreferences.Defaults.Keys.Any(payload.ContainsKey);
        }

        /// <summary>
        /// Checks a submitted selection against the values offered by the form.
        /// </summary>
        /// <param name="payload">The submitted fields.</param>
        /// <param name="field">The selection name.</param>
        /// <param name="choices">The available values.</param>
        /// <param name="result">The validation result receiving any error.</param>
        /// <param name="request">The request used for translation.</param>
        /// <param name="automatic">
        /// Whether the selection allows a default value. Such a selection is reset by
        /// <see cref="ProfileRegionalFormats.Automatic"/>; an empty value leaves the stored one unchanged.
        /// </param>
        private static void CheckChoice(RestApiCrudFormData payload, string field, IEnumerable<string> choices,
            IRestApiValidationResult result, IRequest request, bool automatic = true)
        {
            var choice = payload.TryRead<string>(field);
            if (choice.State == RestApiFormFieldState.Missing)
            {
                return;
            }

            if (automatic && choice.State == RestApiFormFieldState.Empty)
            {
                // every offered entry carries a value, so an empty one is a stored setting the
                // form does not list (an interface language without translations, a time zone
                // set elsewhere): keep it instead of erasing it
                payload.Remove(field);
                return;
            }

            if (automatic && choice.Value == ProfileRegionalFormats.Automatic)
            {
                payload[field] = null;
                return;
            }

            var comparer = field == nameof(Model.Entities.Identity.WeekStart) ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
            if (choice.State != RestApiFormFieldState.Valid || !choices.Contains(choice.Value, comparer))
            {
                result.Add(I18N.Translate(request, "kleenestar.core:profile.appearance.unoffered"), field);
            }
        }

        /// <summary>
        /// Supplies the phone control with a single number while preserving the stored fields.
        /// </summary>
        /// <param name="request">The request for the profile form.</param>
        /// <param name="data">The sanitized identity of the caller.</param>
        /// <returns>The profile fields including the international phone number.</returns>
        protected override IRestApiCrudResultRetrieve RetrieveForUpdate(IRequest request, Model.Entities.Identity data)
        {
            var result = base.RetrieveForUpdate(request, data);
            if (result.Data is IDictionary<string, object> fields)
            {
                fields[PhoneNumberField] = InternationalPhone(data);
                fields[StartPagePreference.Field] = StartPagePreference.Get(data.Id);
                var preferences = NotificationPreferences.Get(data.Id);
                fields[NotificationPreferences.Field] = preferences.Popups ? NotificationPreferences.All : NotificationPreferences.Center;
                foreach (var field in NotificationPreferences.Defaults.Keys)
                {
                    fields[field] = preferences[field];
                }

                foreach (var field in new[] { nameof(Model.Entities.Identity.Language), nameof(Model.Entities.Identity.TimeZone), nameof(Model.Entities.Identity.DateFormat) })
                {
                    if (string.IsNullOrWhiteSpace(fields[field]?.ToString()))
                    {
                        fields[field] = ProfileRegionalFormats.Automatic;
                    }
                }
            }

            return result;
        }

        /// <summary>
        /// Combines the stored calling code and national number unless the number already includes a calling code.
        /// </summary>
        /// <param name="identity">The identity whose number is displayed.</param>
        /// <returns>The international number or an empty string when the number is absent.</returns>
        private static string InternationalPhone(Model.Entities.Identity identity)
        {
            var number = identity.Phone?.Trim();
            if (string.IsNullOrEmpty(number))
            {
                return string.Empty;
            }

            if (number.StartsWith('+') || number.StartsWith("00", StringComparison.Ordinal))
            {
                return PhoneCatalog.Normalize(number) ?? number;
            }

            var prefix = identity.PhoneCountry?.Trim();
            var country = PhoneCatalog.Countries.FirstOrDefault(x => "+" + PhoneCatalog.GetCallingCode(x) == prefix);

            return PhoneCatalog.Normalize(number, country) ?? prefix + number;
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
        /// Retrieves the calling identity, ignoring any other identity the query may name.
        /// </summary>
        /// <param name="query">
        /// The query criteria. Not applied — the caller does not get to choose whose profile is
        /// returned.
        /// </param>
        /// <param name="context">The context in which the query is executed.</param>
        /// <param name="request">The request that provides the operational context.</param>
        /// <returns>
        /// A collection holding the calling identity, or an empty one when no identity can be
        /// resolved for the request.
        /// </returns>
        protected override IEnumerable<Model.Entities.Identity> Retrieve
        (
            IQuery<Model.Entities.Identity> query,
            IQueryContext context,
            IRequest request
        )
        {
            var identityId = CoreHub.SessionManager.GetCurrentIdentityId(request);

            if (identityId == Guid.Empty)
            {
                return [];
            }

            var own = new Query<Model.Entities.Identity>()
                .WhereEquals(x => x.Id, identityId)
                .WithPaging(0, 1);

            return CoreHub.IdentityManager
                .GetIdentities(own, context)
                .Select(Sanitize);
        }

        /// <summary>
        /// Blanks the credential fields of an identity before it leaves the server.
        /// </summary>
        /// <remarks>
        /// The REST serializer reflects over every public property and does not honour
        /// <see cref="System.Text.Json.Serialization.JsonIgnoreAttribute"/>, so a property that
        /// is invisible to a plain serialization still reaches the client here. The password
        /// hash is nothing the profile form has any use for, so it is removed from the copy
        /// that is serialized.
        /// </remarks>
        /// <param name="identity">The identity about to be serialized. May be null.</param>
        /// <returns>The same instance with its credential fields cleared.</returns>
        private static Model.Entities.Identity Sanitize(Model.Entities.Identity identity)
        {
            if (identity is not null)
            {
                identity.PasswordHash = null;
            }

            return identity;
        }

        /// <summary>
        /// Gets the image formats the avatar dialog may send (<see cref="AvatarStorage.Options"/>).
        /// </summary>
        protected override RestApiAvatarUploadOptions ImageOptions => AvatarStorage.Options;

        /// <summary>
        /// Stores the picture an update sends in the icons directory (<see cref="AvatarStorage.Store"/>).
        /// </summary>
        /// <param name="item">The persisted record; the source on a copy, null on a create.</param>
        /// <param name="field">The property the picture belongs to.</param>
        /// <param name="image">The decoded and checked picture.</param>
        /// <param name="request">The HTTP request.</param>
        /// <returns>The address of the stored picture, or null when nothing was stored.</returns>
        protected override string StoreImage(Model.Entities.Identity item, string field, RestApiAvatarUpload image, IRequest request)
        {
            return AvatarStorage.Store(item?.Id, image, request);
        }

        /// <summary>
        /// Removes the stored pictures when an update empties the picture (<see cref="AvatarStorage.Remove"/>).
        /// </summary>
        /// <param name="item">The persisted record; the source on a copy, null on a create.</param>
        /// <param name="field">The property whose picture is removed.</param>
        /// <param name="request">The HTTP request.</param>
        protected override void RemoveImage(Model.Entities.Identity item, string field, IRequest request)
        {
            AvatarStorage.Remove(item?.Id, request);
        }

        /// <summary>
        /// Persists the edited profile settings of the calling identity.
        /// </summary>
        /// <remarks>
        /// Only the fields the profile forms own are taken from the payload. Everything else an
        /// identity carries — its state, its password, the tenant it belongs to, the role the
        /// workspace admins assigned — is administered elsewhere and must not become writable
        /// just because it sits on the same record as the user's own settings.
        /// </remarks>
        /// <param name="existingItem">The currently persisted identity.</param>
        /// <param name="payload">The dynamic payload containing the edited settings.</param>
        /// <param name="request">The HTTP request providing additional context.</param>
        /// <returns>A result object containing information about the update operation.</returns>
        protected override IRestApiCrudResultUpdate Update
        (
            Model.Entities.Identity existingItem,
            RestApiCrudFormData payload,
            IRequest request
        )
        {
            var editable = new RestApiCrudFormData();

            foreach (var entry in payload.Where(x => EditableFields.Contains(x.Key)))
            {
                editable[entry.Key] = entry.Value;
            }

            if (payload.Detach(PhoneNumberField, out var phone))
            {
                var number = PhoneCatalog.Normalize(phone);
                var prefix = number is null ? null : "+" + PhoneCatalog.GetCallingCode(PhoneCatalog.GetCountry(number));
                editable[nameof(Model.Entities.Identity.PhoneCountry)] = prefix;
                editable[nameof(Model.Entities.Identity.Phone)] = number?[prefix.Length..];
            }

            if (payload.TryGetGuidReference(nameof(Model.Entities.Identity.DeputyId), out var deputy))
            {
                editable[nameof(Model.Entities.Identity.DeputyId)] = deputy;
            }

            if (payload.ContainsKey(StartPagePreference.Field))
            {
                if (payload.TryGetGuidReference(StartPagePreference.Field, out var startPage))
                {
                    StartPagePreference.Save(existingItem.Id, startPage ?? StartPagePreference.BuiltIn);
                }

                payload.Remove(StartPagePreference.Field);
                if (editable.Count == 0 && !HasNotificationSettings(payload))
                {
                    return new RestApiCrudResultUpdate();
                }
            }

            if (HasNotificationSettings(payload))
            {
                var preferences = NotificationPreferences.Get(existingItem.Id);
                if (payload.Detach(NotificationPreferences.Field, out var mode))
                {
                    preferences.Popups = mode == NotificationPreferences.All;
                }

                foreach (var field in NotificationPreferences.Defaults.Keys)
                {
                    var choice = payload.TryRead<bool>(field);
                    if (choice.State == RestApiFormFieldState.Valid)
                    {
                        preferences[field] = choice.Value;
                    }
                }

                preferences.Save(existingItem.Id);
                if (editable.Count == 0)
                {
                    return new RestApiCrudResultUpdate();
                }
            }

            // fresh record including the credential omitted from the form
            var persisted = CoreHub.IdentityManager.GetIdentity(existingItem.Id) ?? throw new InvalidOperationException();

            var res = base.Update(persisted, editable, request);

            // an emptied picture binds null; the record then carries its generated icon
            persisted.Avatar ??= CoreHub.GenerateIcon(persisted.Id);

            CoreHub.IdentityManager.Update(persisted);

            return res;
        }

        /// <summary>
        /// Refuses account removal through the profile endpoint.
        /// </summary>
        /// <param name="request">The incoming request.</param>
        /// <returns>A forbidden response.</returns>
        [Method(RequestMethod.DELETE)]
        public override IResponse Delete(IRequest request)
        {
            return new ResponseForbidden();
        }
    }
}
