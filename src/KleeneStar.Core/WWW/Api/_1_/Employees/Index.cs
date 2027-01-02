using KleeneStar.Core.WebIdentity;
using KleeneStar.Core.WebRestApi;
using System;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;
using WebExpress.WebCore.WebSettingPage;

namespace KleeneStar.Core.WWW.Api._1_.Employees
{
    /// <summary>
    /// Which class holds the employees of the installation (<see cref="EmployeeDirectory"/>):
    /// <c>GET</c> and <c>PUT /api/1/employees</c> with
    /// <c>{ "classId", "accountFieldId", "managerFieldId" }</c>. An empty class does without a
    /// directory.
    /// </summary>
    /// <remarks>
    /// The directory decides who approves for others, so only administrators reach it, no
    /// personal access token does, and a change is confirmed like the settings themselves.
    /// </remarks>
    [Title("kleenestar.core:setting.employees.title")]
    [Cache]
    public sealed class Index : IRestApi
    {
        /// <summary>
        /// Answers what is set up, as the load of the form and as a plain read.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The directory.</returns>
        [Method(RequestMethod.GET)]
        public IResponse Retrieve(IRequest request)
        {
            if (!AccountAuthorization.IsAdministrator(request))
            {
                return new ResponseForbidden();
            }

            var settings = EmployeeDirectory.Settings;

            return JsonApi.Json(new
            {
                data = new
                {
                    classId = settings?.ClassId.ToString() ?? string.Empty,
                    accountFieldId = settings?.AccountFieldId.ToString() ?? string.Empty,
                    managerFieldId = settings?.ManagerFieldId.ToString() ?? string.Empty
                }
            });
        }

        /// <summary>
        /// Saves the class and its fields.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The saved directory, or the refusal.</returns>
        [Method(RequestMethod.PUT)]
        public IResponse Update(IRequest request)
        {
            if (!AccountAuthorization.IsAdministrator(request) || CoreHub.SessionManager.GetCurrentCredential(request)?.Personal == true)
            {
                return new ResponseForbidden();
            }

            CoreHub.ComponentHub.ElevationManager.Demand<ManageSettingsAction>(request);

            var payload = JsonApi.Read<Payload>(request);
            var classId = JsonApi.ParseId(payload?.ClassId);

            // only an emptied selection ends the directory: a body that is broken or does not
            // name a class must not take the approvals their line managers
            if (classId is null && payload?.ClassId?.Trim() is not "")
            {
                return JsonApi.Refuse(I18N.Translate(request, "kleenestar.core:setting.employees.class.missing"));
            }

            var settings = classId is null ? null : new EmployeeDirectorySettings
            {
                ClassId = classId.Value,
                AccountFieldId = JsonApi.ParseId(payload.AccountFieldId) ?? Guid.Empty,
                ManagerFieldId = JsonApi.ParseId(payload.ManagerFieldId) ?? Guid.Empty
            };

            if (settings is not null && EmployeeDirectory.Validate(settings) is { } problem)
            {
                return JsonApi.Refuse(I18N.Translate(request, problem));
            }

            EmployeeDirectory.Save(settings, CoreHub.SessionManager.GetCurrentIdentityId(request));
            CoreHub.AddNotification("kleenestar.core:setting.employees.title", "kleenestar.core:setting.employees.saved");

            // the page counts the linked accounts anew
            return JsonApi.Json(new { uri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Settings.Employees>()?.ToString() });
        }

        /// <summary>
        /// The body of a change.
        /// </summary>
        internal sealed class Payload
        {
            /// <summary>Gets or sets the class of the employees, or empty for no directory.</summary>
            public string ClassId { get; set; }

            /// <summary>Gets or sets the field of the account.</summary>
            public string AccountFieldId { get; set; }

            /// <summary>Gets or sets the field of the line manager.</summary>
            public string ManagerFieldId { get; set; }
        }
    }
}
