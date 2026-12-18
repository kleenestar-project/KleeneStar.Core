using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebParameter;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebFragment;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment.Object.Assets
{
    /// <summary>
    /// The QR code card of the full reading view of an asset: the code of the record's address
    /// (<see cref="ObjectQrCode"/>) at the end of the property column, with the address beneath
    /// it for a reader who wants to check where a printed label leads.
    /// </summary>
    /// <remarks>
    /// The reduced view of the list shows the same code beside its overview
    /// (<see cref="ObjectPreviewPropertyFragment"/>). The card is absent for any other kind,
    /// and for an asset whose address cannot be resolved.
    /// </remarks>
    [Section<SectionPropertyPrimary>]
    [Scope<global::KleeneStar.Core.WWW.Asset._objectkey_.Index>]
    [Order(11)]
    [Cache]
    public sealed class AssetPropertyQrCodeCardFragment : FragmentControlPanel
    {
        private readonly IObjectManager _objectManager;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        /// <param name="objectManager">The object manager the object is resolved through.</param>
        public AssetPropertyQrCodeCardFragment(IFragmentContext fragmentContext, IObjectManager objectManager)
            : base(fragmentContext)
        {
            _objectManager = objectManager;
        }

        /// <summary>
        /// Renders the QR code card. Returns <c>null</c> when the fragment's render conditions
        /// exclude it, when no object can be resolved from the request or when the object
        /// carries no code.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <returns>An HTML node representing the rendered control, or <c>null</c>.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            if (!FragmentContext.Conditions.Check(renderContext?.Request))
            {
                return null;
            }

            var request = renderContext?.Request;
            var @object = _objectManager.GetObjectByKey(request?.GetParameter<ObjectKeyParameter>()?.Value);
            var qrCode = ObjectQrCode.Create("object-property-qrcode", @object, request, 4);

            if (qrCode is null)
            {
                return null;
            }

            var address = ObjectQrCode.Address(@object, request);

            var section = new ControlSection("object-property-qrcode-section")
            {
                Header = _ => "kleenestar.core:object.qrcode.header",
                HeaderIcon = _ => new IconQrcode(),
                Layout = _ => TypeLayoutSection.Rule
            };

            var card = new ControlPanel("object-property-qrcode-card")
            {
                Classes = ["ks-object-qrcode-card"]
            };

            card.Add(qrCode);
            card.Add(new ControlText("object-property-qrcode-address")
            {
                Text = _ => address,
                Format = _ => TypeFormatText.Small,
                Classes = ["ks-object-qrcode-address"]
            });

            section.Add(card);

            return section.Render(renderContext, visualTree);
        }
    }
}
