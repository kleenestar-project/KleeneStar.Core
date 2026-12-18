using System;
using WebExpress.WebCore.WebMessage;

namespace KleeneStar.Core.WebUri
{
    /// <summary>
    /// Places a page address the sitemap answered at an origin that is reachable from outside:
    /// the address a link is built on when it leaves the page - a password reset link that is
    /// copied into a mail, the recovery link printed on the console, the QR code of an asset that
    /// is printed on a label.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The sitemap builds page addresses on <c>WebExpress:ExternalUri</c> when one is configured
    /// - the public address, which is what such a link needs - and on the listener binding
    /// otherwise, which is nobody's address from outside (<c>0.0.0.0</c> in the container,
    /// <c>localhost</c> on a server). Without a public address the origin the browser of the
    /// request used is the better guess: the scheme of the request and its <c>Host</c> header,
    /// which keeps a mapped port the request's own address has already replaced by the
    /// listener's. A header that is no bare authority is ignored, so arbitrary text never ends
    /// up in front of a secret.
    /// </para>
    /// <para>
    /// Without a request (at start, in a background job) a relative page is placed on the public
    /// address when one is configured, and left as it is otherwise.
    /// </para>
    /// </remarks>
    public static class PublicAddress
    {
        /// <summary>
        /// Places a page address at the origin the request came from, or on the configured
        /// public address.
        /// </summary>
        /// <param name="page">The page address the sitemap answered.</param>
        /// <param name="request">The request whose origin stands in for a missing public
        /// address, or null.</param>
        /// <returns>The address of the page, absolute where the configuration or the request
        /// allows it.</returns>
        public static string Anchor(string page, IRequest request)
        {
            return Anchor(page, CoreHub.HttpServerContext?.ExternalUri, request?.Uri?.ToString(), request?.Header?.Host);
        }

        /// <summary>
        /// Places a page address at the origin a reader outside can reach.
        /// </summary>
        /// <param name="page">The page address the sitemap answered.</param>
        /// <param name="externalUri">The configured public address, or null.</param>
        /// <param name="requestUri">The address of the request that builds the link, or null.</param>
        /// <param name="requestHost">The <c>Host</c> header of that request, or null.</param>
        /// <returns>The address of the page, absolute where the configuration or the request
        /// allows it.</returns>
        public static string Anchor(string page, string externalUri, string requestUri, string requestHost)
        {
            if (string.IsNullOrWhiteSpace(page))
            {
                return page;
            }

            // a path parses as a file address on some platforms; only a web address is absolute here
            var absolute = Uri.TryCreate(page, UriKind.Absolute, out var pageUri)
                && (pageUri.Scheme == Uri.UriSchemeHttp || pageUri.Scheme == Uri.UriSchemeHttps);

            if (absolute && !string.IsNullOrWhiteSpace(externalUri))
            {
                return page;
            }

            if (!Uri.TryCreate(requestUri, UriKind.Absolute, out var current))
            {
                return !absolute && Uri.TryCreate(externalUri, UriKind.Absolute, out var root)
                    ? root.GetLeftPart(UriPartial.Authority) + "/" + page.TrimStart('/')
                    : page;
            }

            var origin = Uri.TryCreate($"{current.Scheme}://{requestHost?.Trim()}", UriKind.Absolute, out var host)
                && host.PathAndQuery == "/" && string.IsNullOrEmpty(host.UserInfo)
                    ? host.GetLeftPart(UriPartial.Authority)
                    : current.GetLeftPart(UriPartial.Authority);
            var path = absolute ? pageUri.PathAndQuery : "/" + page.TrimStart('/');

            return origin + path;
        }
    }
}
