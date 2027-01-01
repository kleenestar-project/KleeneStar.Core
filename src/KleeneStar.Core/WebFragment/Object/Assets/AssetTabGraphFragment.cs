using System.Net.Http;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebUI.WebFragment;

namespace KleeneStar.Core.WebFragment.Object.Assets
{
    /// <summary>
    /// The content of the asset graph tab: the assets of the workspace and what connects
    /// them, drawn by the framework's graph viewer. A node leads to its object.
    /// </summary>
    [Section<SectionTabTemplatePrimary>]
    [Scope<AssetTabGraphTemplateFragment>]
    [Order(2)]
    [Cache]
    public sealed class AssetTabGraphFragment : FragmentControlPanel
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public AssetTabGraphFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            var id = fragmentContext?.FragmentId?.ToString()?.Replace(".", "-");

            var viewState = new global::KleeneStar.Core.WebControl.TabBoardViewState(id + "-viewstate")
                .State(_ => { })
                .Service<global::KleeneStar.Core.WWW.Api._1_.Assets._workspacekey_.Graph>(service => service.Method(HttpMethod.Get))
                .Resource<AssetGraphResource>(resource => resource
                    .Service<global::KleeneStar.Core.WWW.Api._1_.Assets._workspacekey_.Graph>()
                    .Param("f", "filter")
                    .Param("q", "search"));

            var graph = new ControlDataGraphViewer(id + "-graph")
            {
                Physics = _ => true,

                // a definite height, a percentage resolves against nothing here; each
                // declaration ends in its own semicolon, the control joins them with a space
                Styles = ["height: 70vh;", "min-height: 24rem;"],
                Label = renderContext => I18N.Translate(renderContext, "kleenestar.core:object.view.graph.title")
            };

            graph.Resource<AssetGraphResource>();

            Add(viewState, graph);
        }
    }
}
