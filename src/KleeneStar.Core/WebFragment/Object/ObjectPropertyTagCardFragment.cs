using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using System;
using System.Linq;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebFragment;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment.Object
{
    /// <summary>
    /// Object-scoped property card that shows the tags (labels) attached to the current object
    /// on the detail pages of issues, assets and the add-on kinds, and lets a caller who may
    /// change the object add and remove them.
    /// </summary>
    /// <remarks>
    /// The tags are the framework's tag control over <c>/api/1/tags/{objectkey}</c>, as in the
    /// closing line of documents and posts (<see cref="ObjectEngagementFragment"/>): the chips,
    /// all alike in the info color (a stored <see cref="ObjectTag.Color"/> is not shown), and for
    /// a caller who may change the object the <c>+</c> that adds and the remove on each chip,
    /// with suggestions from the labels already used in the workspace. A reader who may not
    /// change the object sees the chips read-only, and no card at all when there are none.
    /// </remarks>
    [Section<SectionPropertyPrimary>]
    [Scope<global::KleeneStar.Core.WWW.Issue._objectkey_.Index>]
    [Scope<global::KleeneStar.Core.WWW.Asset._objectkey_.Index>]
    [Scope<global::KleeneStar.Core.WebScope.IScopeObjectKindDetail>]
    [Order(7)]
    [Cache]
    public sealed class ObjectPropertyTagCardFragment : FragmentControlPanel
    {
        private readonly IObjectManager _objectManager;
        private readonly IObjectTagManager _tagManager;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The fragment context.</param>
        /// <param name="objectManager">The object manager used to resolve the current object
        /// from the URL-bound object key.</param>
        /// <param name="tagManager">The tag manager used to load the object's tags.</param>
        public ObjectPropertyTagCardFragment(IFragmentContext fragmentContext, IObjectManager objectManager, IObjectTagManager tagManager)
            : base(fragmentContext)
        {
            _objectManager = objectManager;
            _tagManager = tagManager;
        }

        /// <summary>
        /// Renders the tag card for the current object. Returns <c>null</c> when the
        /// fragment's render conditions exclude it, when no object can be resolved from the
        /// request, or when the object carries no tags and the caller may not add any.
        /// </summary>
        /// <param name="renderContext">The render context.</param>
        /// <param name="visualTree">The visual tree.</param>
        /// <returns>The HTML node, or <c>null</c>.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            if (!FragmentContext.Conditions.Check(renderContext?.Request))
            {
                return null;
            }

            var keyParameter = renderContext?.Request?.GetParameter<ObjectKeyParameter>();
            var @object = _objectManager.GetObjectByKey(keyParameter?.Value);

            if (@object is null)
            {
                return null;
            }

            var request = renderContext?.Request;
            var mayWrite = CoreHub.SessionManager.GetCurrentIdentityId(request) != Guid.Empty
                && ContentAuthorization.MayWrite(@object, request);

            if (!mayWrite && !_tagManager.GetTags(@object.Id).Any())
            {
                return null;
            }

            var section = new ControlSection("object-property-tag-section")
            {
                Header = _ => "kleenestar.core:object.property.tag.header",
                HeaderIcon = _ => new IconTags(),
                Layout = _ => TypeLayoutSection.Rule
            };

            section.Add(new ControlDataTag("object-tag-list")
            {
                Readonly = _ => !mayWrite,
                Color = _ => new PropertyColorTag(TypeColorTag.Info),
                Placeholder = _ => "kleenestar.core:object.tags.placeholder",
                ServiceFactory = ctx => DataServiceDescriptor.QueryData
                (
                    CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Tags._objectkey_.Index>()
                        .BindParameters(ctx.Request)
                        .ToString()
                )
            });

            return section.Render(renderContext, visualTree);
        }
    }
}
