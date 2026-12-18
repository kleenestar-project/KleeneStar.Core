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

namespace KleeneStar.Core.WWW.Api._1_.CommentUsers
{
    /// <summary>
    /// REST endpoint behind the users service of the comment thread
    /// (<see cref="WebFragment.Object.ObjectCommentDockFragment"/>): it resolves the authors the
    /// thread names into the records the avatars are drawn from. The URL is
    /// <c>/api/1/commentusers?ids=name,name</c>.
    /// </summary>
    /// <remarks>
    /// The thread names authors, likers and reacting users by display name
    /// (<c>/api/1/comments/{objectkey}</c>), so the ids asked for are names and every record
    /// answers with the name it was asked for as its id: <c>{ id, name, initials, color, image }</c>.
    /// The image is the account's portrait (<see cref="ObjectBoardProjection.AvatarImage"/>), the
    /// one the people card and the watchers show; a name of no account is answered with its
    /// initials only. Only a signed-in caller is answered, so the endpoint does not tell an
    /// anonymous caller which names are accounts.
    /// </remarks>
    [Title("kleenestar.core:comment.users.api.title")]
    public sealed class Index : IRestApi
    {
        /// <summary>
        /// Serialisation options of the answer, in the camelCase the comment control reads.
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
        /// Handles <c>GET ?ids=…</c>: answers a record per name asked for.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The JSON array of user records.</returns>
        [Method(RequestMethod.GET)]
        public IResponse Retrieve(IRequest request)
        {
            var names = (request?.GetParameter("ids")?.Value ?? string.Empty)
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var payload = names.Count == 0 || CoreHub.SessionManager.GetCurrentIdentityId(request) == Guid.Empty
                ? []
                : Resolve(names);

            return new ResponseOK
            {
                Content = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload, _jsonOptions))
            }
                .AddHeaderContentType("application/json");
        }

        /// <summary>
        /// Resolves names into user records, preferring an active account where several share
        /// a name.
        /// </summary>
        /// <param name="names">The display names.</param>
        /// <returns>One record per name.</returns>
        public static List<object> Resolve(IReadOnlyList<string> names)
        {
            var wanted = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
            var accounts = CoreHub.IdentityManager
                .GetIdentities(new Query<Identity>())
                .Where(x => !string.IsNullOrWhiteSpace(x.Name) && wanted.Contains(x.Name))
                .GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(x => x.Key, x => x.OrderBy(i => i.State == IdentityState.Active ? 0 : 1).First(), StringComparer.OrdinalIgnoreCase);

            return [.. names.Select(name =>
            {
                accounts.TryGetValue(name, out var identity);

                return (object)new
                {
                    Id = name,
                    Name = name,
                    Initials = ObjectBoardProjection.Initials(name),
                    Color = identity is null ? null : ObjectBoardProjection.AvatarColor(identity.Id),
                    Image = ObjectBoardProjection.AvatarImage(identity)
                };
            })];
        }
    }
}
