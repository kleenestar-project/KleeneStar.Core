using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WWW.Api._1_.AssigneeUsers
{
    /// <summary>
    /// REST endpoint behind the users service of the scrum backlog: it answers the accounts an
    /// item can be assigned to, which the assign and estimate dialog offers in its selection
    /// field. The URL is <c>/api/1/assigneeusers</c>.
    /// </summary>
    /// <remarks>
    /// The dialog loads the candidates once and searches them in the browser, so a plain
    /// <c>GET</c> answers every active account, ordered by name; <c>?search=…</c> (or
    /// <c>?q=…</c>) narrows them by name or e-mail. Each record is
    /// <c>{ id, name, initials, color, image, self }</c>, the id being the account id the backlog
    /// writes as the assignee and <c>self</c> marking the caller's own account, for whom the
    /// dialog offers <em>Assign to me</em>. Only a signed-in caller is answered, so the endpoint
    /// does not list the accounts to an anonymous caller.
    /// </remarks>
    [Title("kleenestar.core:object.assignee.users.api.title")]
    public sealed class Index : IRestApi
    {
        /// <summary>
        /// Serialisation options of the answer, in the camelCase the backlog reads.
        /// </summary>
        private static readonly JsonSerializerOptions _jsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        };

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Index()
        {
        }

        /// <summary>
        /// Handles <c>GET</c>: answers the active accounts, narrowed by the search term when
        /// one is given.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The JSON array of user records.</returns>
        [Method(RequestMethod.GET)]
        public IResponse Retrieve(IRequest request)
        {
            var search = request?.GetParameter("search")?.Value;
            if (string.IsNullOrWhiteSpace(search))
            {
                search = request?.GetParameter("q")?.Value;
            }

            var caller = CoreHub.SessionManager.GetCurrentIdentityId(request);
            var payload = caller == Guid.Empty
                ? []
                : Candidates(search, caller);

            return new ResponseOK
            {
                Content = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload, _jsonOptions))
            }
                .AddHeaderContentType("application/json");
        }

        /// <summary>
        /// Lists the active accounts an item can be assigned to, ordered by name.
        /// </summary>
        /// <param name="search">The term name or e-mail must contain, or empty for every account.</param>
        /// <param name="caller">The caller, whose record is marked as their own.</param>
        /// <returns>One record per account.</returns>
        public static List<object> Candidates(string search, Guid caller)
        {
            var term = search?.Trim();

            return [.. CoreHub.IdentityManager
                .GetIdentities(new Query<Identity>())
                .Where(x => x.State == IdentityState.Active && !string.IsNullOrWhiteSpace(x.Name))
                .Where(x => string.IsNullOrEmpty(term)
                    || x.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || (x.Email ?? string.Empty).Contains(term, StringComparison.OrdinalIgnoreCase))
                .OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(x => (object)new
                {
                    Id = x.Id.ToString(),
                    x.Name,
                    Initials = ObjectBoardProjection.Initials(x.Name),
                    Color = ObjectBoardProjection.AvatarColor(x.Id),
                    Image = ObjectBoardProjection.AvatarImage(x),
                    Self = x.Id == caller ? true : (bool?)null
                })];
        }
    }
}
