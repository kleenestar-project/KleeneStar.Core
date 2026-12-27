using KleeneStar.Core.WebPortal;
using System;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;

namespace KleeneStar.Core.WWW.Api._1_
{
    /// <summary>
    /// Answers the refusals of the portal administration.
    /// </summary>
    internal static class ServicePortalApi
    {
        /// <summary>
        /// Runs a change and answers a refusal with its translated reason.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <param name="action">The change.</param>
        /// <returns>The response.</returns>
        public static IResponse Run(IRequest request, Func<IResponse> action)
        {
            try
            {
                return action();
            }
            catch (ServicePortalRefusal ex)
            {
                return WebRestApi.JsonApi.Refuse(I18N.Translate(request, ex.Message));
            }
        }
    }
}
