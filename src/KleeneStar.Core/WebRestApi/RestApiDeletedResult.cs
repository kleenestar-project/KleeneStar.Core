using System.Text;
using System.Text.Json;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.WebMessage;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// The answer of a delete that names the page to go on with, since the page of the record is
    /// gone.
    /// </summary>
    /// <remarks>
    /// The JSON answer is <c>{ "uri": … }</c>. It has no <c>message</c>, because a message keeps
    /// the dialog open to show it. Whether the address is followed is the page's decision: a list
    /// the record was deleted from stays where it is.
    /// </remarks>
    public sealed class RestApiDeletedResult : RestApiCrudResultDelete
    {
        /// <summary>
        /// Gets or sets the address of the page to go on with.
        /// </summary>
        public string Uri { get; set; }

        /// <summary>
        /// Converts the result into its JSON response.
        /// </summary>
        /// <returns>The response.</returns>
        public override Response ToResponse()
        {
            return new ResponseOK
            {
                Content = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { uri = Uri }))
            }
                .AddHeaderContentType("application/json");
        }
    }
}
