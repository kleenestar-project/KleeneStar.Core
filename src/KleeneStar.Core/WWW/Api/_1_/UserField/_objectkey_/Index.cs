using KleeneStar.Core.WebAttribute;
using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Linq;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;
using AssigneeApi = global::KleeneStar.Core.WWW.Api._1_.Assignee._objectkey_.Index;
using FieldEntity = KleeneStar.Model.Entities.Field;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WWW.Api._1_.UserField._objectkey_
{
    /// <summary>
    /// REST endpoint behind the person row of a user field in the details of an object
    /// (<see cref="WebControl.ObjectFieldSheet"/>), the framework's
    /// <see cref="ControlDataAssignment"/>, the same row the assignee of the people card is.
    /// The URL is <c>/api/1/userfield/{objectkey}?field={field id}</c>.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    ///   <item><c>GET</c> answers <c>{ assignee, self, mayChange }</c> and changes nothing.</item>
    ///   <item><c>PUT</c> with <c>{ userId }</c> writes that account into the field, without a
    ///   user id the caller.</item>
    ///   <item><c>DELETE</c> clears the field, unless it is required.</item>
    /// </list>
    /// A user field stores the display name of the person, which is what the readers of the
    /// value (WQL, export, the tables) read; the row maps it back to the account of that name
    /// for the portrait. A name that names no account is shown as it is, with its initials.
    /// The write is one commit, like a save of the field through the object endpoint.
    /// </remarks>
    [Title("kleenestar.core:object.userfield.api.title")]
    [ObjectKeySegment]
    [Cache]
    [WriteScope(AccessTokenScope.WriteTickets)]
    public sealed class Index : RestApiAssignment<ObjectEntity>
    {
        /// <summary>
        /// The query parameter naming the field.
        /// </summary>
        public const string FieldParameter = "field";

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Index()
        {
        }

        /// <summary>
        /// Resolves the object the address names, through the object manager, so an object the
        /// caller may not read is not found.
        /// </summary>
        /// <param name="context">The query context.</param>
        /// <param name="request">The request.</param>
        /// <returns>The object, or <see langword="null"/>.</returns>
        protected override ObjectEntity RetrieveItem(IQueryContext context, IRequest request)
        {
            return CoreHub.ObjectManager.GetObjectByKey(request?.GetParameter<ObjectKeyParameter>()?.Value);
        }

        /// <summary>
        /// Returns the person the field names.
        /// </summary>
        /// <param name="item">The object.</param>
        /// <param name="context">The query context.</param>
        /// <param name="request">The request.</param>
        /// <returns>The person, or <see langword="null"/> when the field is empty.</returns>
        protected override RestApiAssignmentItem RetrieveAssignee(ObjectEntity item, IQueryContext context, IRequest request)
        {
            var field = ResolveField(item, request);

            return field is null
                ? null
                : ToItem(CoreHub.ValueManager.GetValue(item.Id, field.Id)?.Data);
        }

        /// <summary>
        /// Returns the caller, so the row can tell the caller's entry from somebody else's.
        /// </summary>
        /// <param name="context">The query context.</param>
        /// <param name="request">The request.</param>
        /// <returns>The caller, or <see langword="null"/> when nobody is signed in.</returns>
        protected override RestApiAssignmentItem RetrieveSelf(IQueryContext context, IRequest request)
        {
            return AssigneeApi.ToItem(CoreHub.SessionManager.GetCurrentIdentityId(request));
        }

        /// <summary>
        /// Determines whether the caller may change the field: a signed-in caller who may write
        /// the object, for a user field of its class.
        /// </summary>
        /// <param name="item">The object.</param>
        /// <param name="context">The query context.</param>
        /// <param name="request">The request.</param>
        /// <returns><see langword="true"/> when the field may be changed.</returns>
        protected override bool MayChange(ObjectEntity item, IQueryContext context, IRequest request)
        {
            return ResolveField(item, request) is not null && AssigneeApi.MayChange(item, request);
        }

        /// <summary>
        /// Writes an account into the field, or the caller when no account is named.
        /// </summary>
        /// <param name="item">The object.</param>
        /// <param name="userId">The account, or empty for the caller.</param>
        /// <param name="context">The query context.</param>
        /// <param name="request">The request.</param>
        /// <returns><see langword="true"/> when the field was written.</returns>
        protected override bool Assign(ObjectEntity item, string userId, IQueryContext context, IRequest request)
        {
            var field = ResolveField(item, request);

            if (field is null || !AssigneeApi.MayChange(item, request))
            {
                return false;
            }

            var identityId = string.IsNullOrWhiteSpace(userId)
                ? CoreHub.SessionManager.GetCurrentIdentityId(request)
                : Guid.TryParse(userId, out var parsed) ? parsed : Guid.Empty;

            if (identityId == Guid.Empty
                || CoreHub.IdentityManager.GetIdentity(identityId) is not { State: IdentityState.Active } identity
                || string.IsNullOrWhiteSpace(identity.Name))
            {
                return false;
            }

            using var held = ObjectWriteRules.HoldUnique([field]);

            if (field.Unique
                && !string.Equals(CoreHub.ValueManager.GetValue(item.Id, field.Id)?.Data, identity.Name, StringComparison.Ordinal)
                && new[] { identity.Name, identity.Id.ToString() }.Any(x => ObjectWriteRules.IsTaken(field, x, item.Id)))
            {
                throw UniqueValueRefusal.Of(request, field.DisplayName ?? field.Name);
            }

            Write(item, field, identity.Name, request);

            return true;
        }

        /// <summary>
        /// Clears the field, unless it is required.
        /// </summary>
        /// <param name="item">The object.</param>
        /// <param name="context">The query context.</param>
        /// <param name="request">The request.</param>
        protected override void Unassign(ObjectEntity item, IQueryContext context, IRequest request)
        {
            var field = ResolveField(item, request);

            if (field is not null && !field.Required && AssigneeApi.MayChange(item, request))
            {
                Write(item, field, null, request);
            }
        }

        /// <summary>
        /// Converts the stored value of a user field into the entry the row shows: the active
        /// account of that name with its portrait, else the name alone with its initials.
        /// </summary>
        /// <param name="name">The stored display name, or <see langword="null"/>.</param>
        /// <returns>The entry, or <see langword="null"/> for an empty field.</returns>
        public static RestApiAssignmentItem ToItem(string name)
        {
            var stored = name?.Trim();

            if (string.IsNullOrEmpty(stored))
            {
                return null;
            }

            var identity = CoreHub.IdentityManager
                .GetIdentities(new Query<Identity>())
                .Where(x => string.Equals(x.Name, stored, StringComparison.OrdinalIgnoreCase))
                .OrderBy(x => x.State == IdentityState.Active ? 0 : 1)
                .FirstOrDefault();

            if (identity is not null)
            {
                return AssigneeApi.ToItem(identity.Id);
            }

            return new RestApiAssignmentItem
            {
                Id = stored,
                Name = stored,
                Initials = ObjectBoardProjection.Initials(stored)
            };
        }

        /// <summary>
        /// Resolves the user field the request names among the active fields of the object's
        /// class.
        /// </summary>
        /// <param name="item">The object.</param>
        /// <param name="request">The request.</param>
        /// <returns>The field, or <see langword="null"/> when the request names no user field
        /// of the class.</returns>
        private static FieldEntity ResolveField(ObjectEntity item, IRequest request)
        {
            if (item is null || !Guid.TryParse(request?.GetParameter(FieldParameter)?.Value, out var fieldId))
            {
                return null;
            }

            return WebManager.ClassFields.All(item.ClassId)
                .FirstOrDefault(x => x.Id == fieldId
                    && x.FieldType == FieldType.User
                    && !x.Deprecated
                    && x.State == FieldState.Active);
        }

        /// <summary>
        /// Stores the value of the field as one commit of the caller.
        /// </summary>
        /// <param name="item">The object.</param>
        /// <param name="field">The user field.</param>
        /// <param name="name">The display name, or <see langword="null"/> to clear the field.</param>
        /// <param name="request">The request.</param>
        private static void Write(ObjectEntity item, FieldEntity field, string name, IRequest request)
        {
            var currentUser = CoreHub.SessionManager.GetCurrentIdentityId(request);

            using (CoreHub.CommitManager.BeginCommit(item.Id, CommitType.Updated, currentUser))
            {
                var existing = CoreHub.ValueManager.GetValue(item.Id, field.Id);

                if (existing is null)
                {
                    if (string.IsNullOrEmpty(name))
                    {
                        return;
                    }

                    CoreHub.ValueManager.Add(new Value
                    {
                        ObjectId = item.Id,
                        FieldId = field.Id,
                        Data = name,
                        Created = DateTime.UtcNow,
                        Updated = DateTime.UtcNow
                    });
                }
                else
                {
                    existing.Data = name ?? string.Empty;
                    existing.Updated = DateTime.UtcNow;
                    CoreHub.ValueManager.Update(existing);
                }

                if (currentUser != Guid.Empty)
                {
                    item.UpdaterId = currentUser;
                }

                item.Updated = DateTime.UtcNow;
                CoreHub.ObjectManager.Update(item);
            }
        }
    }
}
