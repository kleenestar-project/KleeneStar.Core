using KleeneStar.Core.WebParameter;
using KleeneStar.Model.Entities;
using System.Collections.Generic;
using WebExpress.WebCore.WebEndpoint;
using WebExpress.WebCore.WebPage;
using WebExpress.WebCore.WebUri;

namespace KleeneStar.Core.WebUri
{
    /// <summary>
    /// The breadcrumb of a page beneath a workspace: the application, the workspace (linking its
    /// home), then the given pages, each shown with its own title and icon.
    /// </summary>
    /// <remarks>
    /// The core's administration pages build the same trail by hand (classes, templates); a
    /// plugin page beneath a workspace key segment - the automation rules, the integrations -
    /// gets it from here: <c>visualTree.BreadcrumbUri = WorkspaceBreadcrumb.For(renderContext,
    /// workspace, overviewUri, renderContext.Request.Uri)</c>. A page of the trail that has no
    /// address (a page not registered) is left out.
    /// </remarks>
    public static class WorkspaceBreadcrumb
    {
        /// <summary>
        /// Builds the breadcrumb address of a page beneath a workspace.
        /// </summary>
        /// <param name="renderContext">The context of the page being rendered.</param>
        /// <param name="workspace">The workspace, or <c>null</c> when it is unknown.</param>
        /// <param name="pages">The addresses of the pages after the workspace, the current page
        /// last.</param>
        /// <returns>The address the breadcrumb renders.</returns>
        public static IUri For(IRenderContext renderContext, Workspace workspace, params IUri[] pages)
        {
            var route = renderContext.PageContext.ApplicationContext.Route
                .Concat(new WorkspaceKeyUriPathSegmentVariable<WorkspaceKeyParameter>()
                {
                    Value = workspace?.Key,
                    Uri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Issues._workspacekey_.Index>()?
                        .BindParameters(renderContext.Request)
                });
            var segments = new List<IUriPathSegment>();
            var index = 0;

            foreach (var page in pages)
            {
                if (page is null)
                {
                    continue;
                }

                // the segment's text is a placeholder: the trail shows the title and icon of the
                // page its address belongs to
                segments.Add(new UriPathSegmentConstant($"page{index++}") { Uri = page });
            }

            if (segments.Count > 0)
            {
                route = route.Concat([.. segments]);
            }

            return route.ToUri().BindParameters(renderContext.Request);
        }
    }
}
