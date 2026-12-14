using KleeneStar.Core.WebReport;
using System.Text.Json;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;

namespace KleeneStar.Core.WWW.Api._1_.Profile
{
    /// <summary>
    /// Exports the caller's profile fields without credentials or related accounts.
    /// </summary>
    public sealed class Export : IRestApi
    {
        /// <summary>
        /// Builds a JSON attachment from the signed in account.
        /// </summary>
        /// <param name="request">The request identifying the caller.</param>
        /// <returns>The profile download or a refusal for an anonymous request.</returns>
        [Method(RequestMethod.GET)]
        public IResponse Get(IRequest request)
        {
            var account = CoreHub.IdentityManager.GetCurrentIdentity(request);
            if (account is null)
            {
                return new ResponseForbidden();
            }

            var data = JsonSerializer.SerializeToUtf8Bytes(new
            {
                account.Name,
                account.UserName,
                account.Email,
                account.Bio,
                account.PhoneCountry,
                account.Phone,
                account.Website,
                account.Location,
                account.Position,
                account.Language,
                account.TimeZone,
                account.DateFormat,
                WeekStart = account.WeekStart.ToString(),
                account.Department,
                account.CostCenter,
                account.Role,
                account.PersonnelNumber
            }, new JsonSerializerOptions { WriteIndented = true });

            var response = ObjectExport.Attachment(data, "application/json; charset=utf-8", "profile.json");
            response.Header.CacheControl = "no-store";

            return response;
        }
    }
}
