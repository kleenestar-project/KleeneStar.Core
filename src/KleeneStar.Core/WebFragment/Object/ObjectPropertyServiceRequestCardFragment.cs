using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebPortal;
using KleeneStar.Model.Entities;
using System;
using System.Linq;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebFragment;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment.Object
{
    /// <summary>
    /// Names the service request the object was ordered with in the portal.
    /// </summary>
    [Section<SectionPropertyPrimary>]
    [Scope<global::KleeneStar.Core.WWW.Issue._objectkey_.Index>]
    [Scope<global::KleeneStar.Core.WWW.Asset._objectkey_.Index>]
    [Scope<global::KleeneStar.Core.WebScope.IScopeObjectKindDetail>]
    [Order(1)]
    [Cache]
    public sealed class ObjectPropertyServiceRequestCardFragment : FragmentControlPanel
    {
        private readonly IObjectManager _objectManager;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        /// <param name="objectManager">The object manager.</param>
        public ObjectPropertyServiceRequestCardFragment(IFragmentContext fragmentContext, IObjectManager objectManager)
            : base(fragmentContext)
        {
            _objectManager = objectManager;
        }

        /// <summary>
        /// Renders the section.
        /// </summary>
        /// <param name="renderContext">The render context.</param>
        /// <param name="visualTree">The visual tree.</param>
        /// <returns>The section, or null where it has nothing to say.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            if (!FragmentContext.Conditions.Check(renderContext?.Request))
            {
                return null;
            }

            var request = renderContext?.Request;
            var @object = _objectManager.GetObjectByKey(request?.GetParameter<ObjectKeyParameter>()?.Value);

            if (@object is null)
            {
                return null;
            }

            if (CoreHub.ServicePortalManager.GetServiceRequestOf(@object.Id) is not { } record)
            {
                return null;
            }

            var template = CoreHub.TemplateManager.GetTemplate(record.TemplateId);
            var name = template?.Name ?? record.Name;
            var section = new ControlSection("object-property-servicerequest-section")
            {
                Header = _ => "kleenestar.core:object.property.servicerequest.header",
                HeaderIcon = _ => new IconPaperPlane(),
                Layout = _ => TypeLayoutSection.Rule
            };

            var row = new ControlPanel("object-property-servicerequest") { Classes = ["d-flex", "align-items-center", "gap-2"] };

            if (template?.Icon is { } icon)
            {
                row.Add(new ControlIcon() { Icon = _ => icon });
            }

            row.Add(new ControlText() { Text = _ => name });
            section.Add(row);

            return section.Render(renderContext, visualTree);
        }
    }
}
