using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebFragment.Object.Documents;
using KleeneStar.Core.WebParameter;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebFragment;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;
using WebExpress.WebUI.WebSection;

namespace KleeneStar.Core.WebFragment.Object
{
    /// <summary>
    /// Supplies the modal header icon for editors that build their title bar from a form header.
    /// </summary>
    [Section<SectionFormHeaderPrimary>]
    [Scope<ObjectProseEditorFragment>]
    [Scope<ObjectProseEditorPageFragment>]
    [Scope<DocumentHomeEditorFragment>]
    [Scope<ObjectSpreadsheetEditorFragment>]
    [Scope<ObjectSpreadsheetEditorPageFragment>]
    [Cache]
    public sealed class ObjectEditorIconFragment : ControlIcon, IFragmentControl<ControlIcon>
    {
        /// <summary>
        /// Gets the context of the fragment.
        /// </summary>
        public IFragmentContext FragmentContext { get; }

        /// <summary>
        /// Initializes the icon for the editor that owns the form.
        /// </summary>
        /// <param name="fragmentContext">The context identifying the editor.</param>
        public ObjectEditorIconFragment(IFragmentContext fragmentContext)
        {
            FragmentContext = fragmentContext;

            // the editor shows an object, so its title bar carries the icon of the object's
            // class, as every other surface does; the glyph of the renderer is the fallback
            // for a class without a picture
            var fallback = typeof(ObjectSpreadsheetEditorFragmentBase).IsAssignableFrom(fragmentContext.Scope)
                ? (IIcon)new IconTable()
                : new IconFileLines();
            var home = fragmentContext.Scope == typeof(DocumentHomeEditorFragment);

            Icon = renderContext => ObjectIcon.Resolve(home
                ? DocumentHome.Resolve(renderContext?.Request)
                : CoreHub.ObjectManager.GetObjectByKey(renderContext?.Request?.GetParameter<ObjectKeyParameter>()), fallback);
        }

        /// <summary>
        /// Marks the decorative icon for placement beside the editable title.
        /// </summary>
        /// <param name="renderContext">The context in which the icon is rendered.</param>
        /// <param name="visualTree">The visual tree of the editor.</param>
        /// <returns>The icon element for the modal header.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            return new HtmlElementTextSemanticsSpan(base.Render(renderContext, visualTree))
            {
                Class = "wx-modal-icon"
            }
                .AddUserAttribute("aria-hidden", "true");
        }
    }
}
