using System;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment.HierarchyPath
{
    /// <summary>
    /// Resolves the addresses the hierarchy path dialog talks to. Each carries the view and the
    /// context the dialog was opened for, which a new path is stored under.
    /// </summary>
    internal static class HierarchyPathService
    {
        /// <summary>
        /// Returns the endpoint of the paths with the view and context the dialog was opened for,
        /// which the endpoint stores a new path under.
        /// </summary>
        /// <param name="renderContext">The render context of the dialog.</param>
        /// <returns>The address, or null without a view.</returns>
        public static string Resolve(IRenderControlContext renderContext)
        {
            return With(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.HierarchyPaths.Index>()?.ToString(), renderContext?.Request);
        }

        /// <summary>
        /// Appends the view and the context of a request to an address.
        /// </summary>
        /// <param name="uri">The address.</param>
        /// <param name="request">The request naming the view and the context.</param>
        /// <returns>The address, or null without an address or a view.</returns>
        public static string With(string uri, IRequest request)
        {
            var query = Query(request);

            return uri is null || query is null
                ? null
                : uri + (uri.Contains('?') ? "&" + query[1..] : query);
        }

        /// <summary>
        /// Returns the query naming the view and the context of a request.
        /// </summary>
        /// <param name="request">The request naming the view and the context.</param>
        /// <returns>The query, starting with <c>?</c>; null without a view.</returns>
        public static string Query(IRequest request)
        {
            var view = request?.GetParameter("view")?.Value;
            var context = request?.GetParameter("context")?.Value;

            if (string.IsNullOrWhiteSpace(view) || view == "null")
            {
                return null;
            }

            context = string.IsNullOrWhiteSpace(context) || context == "null" ? string.Empty : context;

            return $"?view={Uri.EscapeDataString(view)}&context={Uri.EscapeDataString(context)}";
        }
    }
}
