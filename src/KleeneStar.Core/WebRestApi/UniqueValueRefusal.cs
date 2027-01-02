using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebMessage;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// Tells the caller of an endpoint that another object has the value of a unique field.
    /// </summary>
    internal static class UniqueValueRefusal
    {
        /// <summary>
        /// Creates the refusal, in the language of the request.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <param name="fieldName">The field as it is shown.</param>
        /// <returns>The refusal.</returns>
        public static RestApiRefusal Of(IRequest request, string fieldName)
        {
            return new RestApiRefusal(I18N.Translate(request, "kleenestar.core:field.unique.taken", fieldName));
        }
    }
}
