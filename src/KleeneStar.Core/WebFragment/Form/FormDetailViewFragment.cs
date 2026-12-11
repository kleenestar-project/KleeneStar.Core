using KleeneStar.Core.WebParameter;
using System;
using System.Linq;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebApp.WebData;
using WebExpress.WebApp.WebFragment;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebUri;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment.Form
{
    /// <summary>
    /// Represents a fragment control that displays the three fixed forms (create, edit, view) per
    /// class within a ControlView. This fragment is only rendered for standard forms. Additional
    /// forms do not have these predefined views and will display an empty or custom layout instead.
    /// </summary>
    /// <remarks>
    /// The editor is offered only where the form's class reads its forms - a class rendered as
    /// prose asks for no fields and shows none, so <see cref="FormProseNoticeFragment"/> takes
    /// this fragment's place there. See <see cref="FormRendererCondition"/>.
    /// </remarks>
    [Section<SectionContentPrimary>]
    [Scope<global::KleeneStar.Core.WWW.Form._formid_.Index>]
    [Condition<FormFieldRendererCondition>]
    [Cache]
    public sealed class FormDetailViewFragment : FragmentControlDataFormEditor
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public FormDetailViewFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            ServiceFactory = renderContext => DataServiceDescriptor.QueryData(GetUri(renderContext).ToString());

            // the administrators of the class draft: every change goes to the draft, which the
            // masks in use never see, and the form is replaced only by Publish. Anyone else the
            // editor is offered to has no draft to resume - their saves are refused anyway
            DraftServiceFactory = renderContext => DataServiceDescriptor.DraftData(GetDraftUri(renderContext)?.ToString());
            Draft = renderContext => renderContext?.Request?.GetParameter<FormIdParameter>() is { } formId
                && Guid.TryParse(formId.Value, out var guid)
                && global::KleeneStar.Core.WWW.Api._1_.Forms.FormEditor.MayDraft(guid, renderContext.Request);

            // the editor is the whole page rather than a block among others, so it takes the
            // height the content region offers instead of growing with the form it edits:
            // otherwise the page scrolls around it and carries the form name above and the
            // save state below off the screen while the user is still working in the middle
            Fill = _ => true;
            StateFactory = BuildState;
        }

        /// <summary>
        /// Renders the control as an HTML node.
        /// </summary>
        /// <param name="renderContext">
        /// The context in which the control is rendered.
        /// </param>
        /// <param name="visualTree">
        /// The visual tree representing the control's structure.
        /// </param>
        /// <returns>
        /// An HTML node representing the rendered control.
        /// </returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            return base.Render(renderContext, visualTree)?
                .RemoveClass("wx-webapp-restform-editor")
                .AddClass("wx-kleenestar-form-editor");
        }

        /// <summary>
        /// Supplies editor settings and identifies the owners of inherited fields and tabs.
        /// </summary>
        /// <param name="renderContext">The current rendering context.</param>
        /// <returns>The initial editor state for the requested form.</returns>
        private static DataState BuildState(IRenderControlContext renderContext)
        {
            var state = DataState.Create().Set("nonRenamableNodeKinds", new[] { "field" });
            var form = CoreHub.FormManager.GetForm(renderContext.Request.GetParameter<FormIdParameter>());
            if (form is null)
            {
                return state;
            }

            var inheritedLabel = I18N.Translate(renderContext.Request, "kleenestar.core:form.inherited.badge");
            var badges = global::KleeneStar.Core.WebManager.ClassFields.All(form.ClassId)
                .Where(field => field.ClassId != form.ClassId)
                .Select(field => (field.Id, Owner: CoreHub.ClassManager.GetClass(field.ClassId)?.Name))
                .Where(field => !string.IsNullOrEmpty(field.Owner))
                .ToDictionary(field => field.Id.ToString(), field => $"{inheritedLabel}: {field.Owner}");
            // a tab base classes contribute to cannot be removed, even where the form extends it
            _ = global::KleeneStar.Core.WebManager.FormInheritance.GetStructure(form.Id, out var inherited);
            var inheritedTabs = inherited.Keys.Select(id => id.ToString()).ToArray();

            return state.Set("nodeBadges", badges).Set("inheritedTabs", inheritedTabs);
        }

        /// <summary>
        /// Generates a URI for the form editor resource based on the specified render context.
        /// </summary>
        /// <param name="renderContext">
        /// The rendering context containing the request and parameters used to construct the URI.
        /// </param>
        /// <returns>
        /// An <see cref="IUri"/> representing the form editor resource with query parameters bound 
        /// from the render context. Returns null if the base URI cannot be resolved.
        /// </returns>
        private static IUri GetUri(IRenderControlContext renderContext)
        {
            var formIdParam = renderContext.Request.GetParameter<FormIdParameter>();
            var restUri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Forms.FormEditor>()?
                .Add(new UriQuery("id", formIdParam?.Value.ToString()))
                .BindParameters(formIdParam)
                .BindParameters(renderContext.Request);

            return restUri;
        }

        /// <summary>
        /// Generates the URI of the draft endpoint of the form. The editor sends no parameters to
        /// it, so the form id rides along in the address as it does for the form endpoint.
        /// </summary>
        /// <param name="renderContext">The rendering context.</param>
        /// <returns>The draft endpoint, or null if its base URI cannot be resolved.</returns>
        private static IUri GetDraftUri(IRenderControlContext renderContext)
        {
            var formIdParam = renderContext.Request.GetParameter<FormIdParameter>();

            return CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Forms.FormEditorDraft>()?
                .Add(new UriQuery("id", formIdParam?.Value.ToString()))
                .BindParameters(formIdParam)
                .BindParameters(renderContext.Request);
        }
    }
}
