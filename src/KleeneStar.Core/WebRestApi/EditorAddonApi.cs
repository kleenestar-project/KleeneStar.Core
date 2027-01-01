using KleeneStar.Model.Entities;
using System;
using System.Globalization;
using System.Text;
using System.Text.Json;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebMessage;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// What the endpoints of the editor add-ons share: reading their parameters and answering.
    /// </summary>
    public static class EditorAddonApi
    {
        private static readonly JsonSerializerOptions _jsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        /// <summary>
        /// Reads a query parameter, blank as absent.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <param name="name">The name of the parameter.</param>
        /// <returns>The value, or <see langword="null"/>.</returns>
        public static string Parameter(IRequest request, string name)
        {
            var value = request?.GetParameter(name)?.Value;

            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        /// <summary>
        /// Reads a number from 1 to a limit.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <param name="name">The name of the parameter.</param>
        /// <param name="fallback">The number when the request names none.</param>
        /// <param name="limit">The largest number.</param>
        /// <returns>The number.</returns>
        public static int Number(IRequest request, string name, int fallback, int limit)
        {
            return int.TryParse(Parameter(request, name), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                ? Math.Clamp(value, 1, limit)
                : fallback;
        }

        /// <summary>
        /// Reads the object a parameter names by its key or its id.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <param name="name">The name of the parameter.</param>
        /// <returns>The object, or <see langword="null"/> when there is none the reader may read.</returns>
        public static Model.Entities.Object Object(IRequest request, string name)
        {
            return Find(Parameter(request, name));
        }

        /// <summary>
        /// Reads an object by its key or its id.
        /// </summary>
        /// <param name="value">The key or the id.</param>
        /// <returns>The object, or <see langword="null"/> when there is none the reader may read.</returns>
        public static Model.Entities.Object Find(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            return Guid.TryParse(value, out var id)
                ? CoreHub.ObjectManager.GetObject(id)
                : CoreHub.ObjectManager.GetObjectByKey(value.Trim());
        }

        /// <summary>
        /// Reads the workspace an add-on is about: the one it names, else that of the page it
        /// stands on.
        /// </summary>
        /// <param name="request">The request with <c>workspace</c> and <c>object</c>.</param>
        /// <returns>The workspace, or <see langword="null"/>.</returns>
        public static Workspace Workspace(IRequest request)
        {
            return Parameter(request, "workspace") is { } key
                ? CoreHub.WorkspaceManager.GetWorkspaceByKey(key)
                : Object(request, "object") is { } @object ? CoreHub.WorkspaceManager.GetWorkspace(@object.WorkspaceId) : null;
        }

        /// <summary>
        /// Answers a payload as json.
        /// </summary>
        /// <param name="payload">The payload.</param>
        /// <returns>The answer.</returns>
        public static IResponse Json(object payload)
        {
            return new ResponseOK { Content = Serialize(payload) }.AddHeaderContentType("application/json");
        }

        /// <summary>
        /// Refuses a request with a reason the author of the document reads.
        /// </summary>
        /// <param name="error">The reason, in the language of the reader.</param>
        /// <returns>The answer.</returns>
        public static IResponse Refuse(string error)
        {
            return new ResponseBadRequest { Content = Serialize(new { error }) }.AddHeaderContentType("application/json");
        }

        /// <summary>
        /// Refuses a request whose WQL statement cannot be read, with the parser's reason in the
        /// language of the reader.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <param name="wql">The statement, or blank for none.</param>
        /// <returns>The answer, or <see langword="null"/> when there is nothing to refuse.</returns>
        public static IResponse RefuseInvalid(IRequest request, string wql)
        {
            return EditorObjectQuery.TryValidate(wql, out var error) ? null : Refuse(I18N.Translate(request, error));
        }

        /// <summary>
        /// Writes a payload as json.
        /// </summary>
        private static byte[] Serialize(object payload)
        {
            return Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload, _jsonOptions));
        }
    }
}
