using KleeneStar.Model.Entities;
using WebExpress.WebApp.WebFragment;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebScope;
using WebExpress.WebUI.WebSection;

namespace KleeneStar.Core.WebFragment.Object.Assets
{
    /// <summary>
    /// Tab template of the curated asset view inside the workspace asset tab control: the
    /// most recently updated assets with search, personal quickfilters (favorites, assigned
    /// to me, created by me, archived), and pagination. The content is contributed by the
    /// <see cref="AssetTabViewFragment"/> scoped to this template.
    /// </summary>
    [Section<SectionTabViewPrimary>]
    [Scope<AssetTabFragment>]
    [Order(0)]
    [Cache]
    public sealed class AssetTabViewTemplateFragment : FragmentControlDataTabTemplate, IScope
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public AssetTabViewTemplateFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            // every tab keeps its own hierarchy path, sort, grouping and chips: the quickbar of
            // the pane is scoped to the id of its tab
            // and its own hierarchy paths, listed and managed through the addresses of the tab
            Bind = _ => global::KleeneStar.Core.WebControl.TabQuickbarScope.Binding(global::KleeneStar.Core.WWW.Api._1_.Assets._workspacekey_.Tab.TableBinding);

            // icon, name and description feed the template picker of the tab control;
            // the control emits the raw values, so the i18n keys are translated here
            Icon = _ => ObjectViewType.Assets.Icon();
            Name = renderContext => I18N.Translate(renderContext, ObjectViewType.Assets.Text());
            Description = renderContext => I18N.Translate(renderContext, ObjectViewType.Assets.Description());
        }
    }
}
