using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.WebMessage;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// The answer of a sign-in that involves the second factor: what is still missing, or the
    /// recovery codes a setup during the sign-in issued.
    /// </summary>
    public sealed class SecondFactorSessionResult : RestApiSessionResult
    {
        /// <summary>
        /// The step that asks for a code.
        /// </summary>
        public const string CodeStep = "code";

        /// <summary>
        /// The step that asks for a second factor to be set up.
        /// </summary>
        public const string SetupStep = "setup";

        private static readonly JsonSerializerOptions _jsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        /// <summary>
        /// Gets or sets the step the sign-in waits for, or <see langword="null"/> once it
        /// succeeded.
        /// </summary>
        public string Step { get; set; }

        /// <summary>
        /// Gets or sets the secret of a setup that just began.
        /// </summary>
        public string Secret { get; set; }

        /// <summary>
        /// Gets or sets the address the QR code of that setup carries.
        /// </summary>
        public string Uri { get; set; }

        /// <summary>
        /// Gets or sets what names that setup when it is confirmed.
        /// </summary>
        public string Setup { get; set; }

        /// <summary>
        /// Gets or sets the recovery codes a confirmed setup issued.
        /// </summary>
        public IReadOnlyList<string> RecoveryCodes { get; set; }

        /// <summary>
        /// Converts the result to a response.
        /// </summary>
        /// <returns>200 for a completed sign-in, 401 while something is missing.</returns>
        public override IResponse ToResponse()
        {
            var content = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new
            {
                Success,
                Message,
                SecondFactor = Step is null ? null : new { Step, Secret, Uri, Setup },
                RecoveryCodes
            }, _jsonOptions));

            if (Success)
            {
                return new ResponseOK { Content = content }.AddHeaderContentType("application/json");
            }

            var response = new ResponseUnauthorized { Content = content }.AddHeaderContentType("application/json");

            // the login form answers the refusal itself; the browser must not ask on its own
            response.Header.WWWAuthenticate = false;

            return response;
        }
    }
}
