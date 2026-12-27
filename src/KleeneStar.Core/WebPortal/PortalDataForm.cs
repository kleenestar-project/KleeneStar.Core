using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebUri;

namespace KleeneStar.Core.WebPortal
{
    /// <summary>
    /// The form a portal page posts to its REST endpoint. A form on a page has to be a data
    /// form: a modal form stays hidden until something opens it.
    /// </summary>
    public static class PortalDataForm
    {
        /// <summary>
        /// Creates a form over an endpoint.
        /// </summary>
        /// <param name="id">The id of the form.</param>
        /// <param name="endpoint">The address of the endpoint, which answers the load by GET
        /// and takes the values by POST.</param>
        /// <param name="success">What happens after a successful submit.</param>
        /// <returns>The form.</returns>
        public static ControlDataForm Create(string id, string endpoint, TypeRestFormSuccess success = TypeRestFormSuccess.Reload)
        {
            return new ControlDataForm(id)
            {
                ServiceFactory = _ => DataServiceDescriptor.FormData(endpoint),
                Method = _ => RequestMethod.POST,
                SuccessAction = _ => success
            };
        }
    }
}
