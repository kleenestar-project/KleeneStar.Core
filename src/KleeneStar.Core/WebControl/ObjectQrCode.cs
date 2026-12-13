using KleeneStar.Core.WebUri;
using KleeneStar.Model.Entities;
using System;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebUI.WebControl;

namespace KleeneStar.Core.WebControl
{
    /// <summary>
    /// The QR code of an asset: the absolute address of its full reading view, drawn by the
    /// framework's <see cref="ControlBarcode"/> so a label printed from it or a phone held
    /// against the screen opens the record.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Only assets carry one. An asset is a physical thing somebody stands in front of - a
    /// device on a shelf, a book, a cable box - and the code is the bridge from the thing to
    /// its record. A document, a blog post or an issue has no such counterpart.
    /// </para>
    /// <para>
    /// The code carries the address of the detail page (<see cref="Model.Entities.ObjectKind"/>
    /// routes through <c>ObjectKindManager.ResolveDetailUri</c>), never data of the record: it
    /// discloses nothing a reader of the page does not have, and whoever scans it still passes
    /// the page guard and the security level of the object. The symbol is encoded in the
    /// browser (byte mode, versions 1 to 10), which keeps the markup to one element.
    /// </para>
    /// </remarks>
    public static class ObjectQrCode
    {
        /// <summary>
        /// Returns whether the object is one that carries a QR code.
        /// </summary>
        /// <param name="object">The object. May be null.</param>
        /// <returns><see langword="true"/> for an asset.</returns>
        public static bool Applies(Model.Entities.Object @object)
        {
            return @object is not null
                && string.Equals(ObjectKind.Normalize(@object.Kind), ObjectKind.Asset, StringComparison.Ordinal);
        }

        /// <summary>
        /// Creates the QR code of the object, or <see langword="null"/> when the object carries
        /// none or its address cannot be resolved.
        /// </summary>
        /// <param name="id">The id of the control.</param>
        /// <param name="object">The object.</param>
        /// <param name="request">The request the page answers, whose origin stands in for a
        /// missing public address.</param>
        /// <param name="moduleWidth">The width of one module in pixels.</param>
        /// <returns>The control, or <see langword="null"/>.</returns>
        public static ControlBarcode Create(string id, Model.Entities.Object @object, IRequest request, int moduleWidth)
        {
            var address = Applies(@object) ? Address(@object, request) : null;

            if (string.IsNullOrWhiteSpace(address))
            {
                return null;
            }

            return new ControlBarcode(id)
            {
                Value = _ => address,
                Type = _ => TypeBarcode.QR,
                ErrorCorrection = _ => TypeErrorCorrectionBarcode.Medium,
                ModuleWidth = _ => moduleWidth,
                ShowText = _ => false,
                Classes = ["ks-object-qrcode"]
            };
        }

        /// <summary>
        /// Builds the absolute address of the object's full reading view.
        /// </summary>
        /// <param name="object">The object.</param>
        /// <param name="request">The request whose origin stands in for a missing public
        /// address (<see cref="PublicAddress"/>).</param>
        /// <returns>The address, or <see langword="null"/>.</returns>
        public static string Address(Model.Entities.Object @object, IRequest request)
        {
            var page = CoreHub.ObjectKindManager.ResolveDetailUri(@object)?.ToString();

            if (string.IsNullOrWhiteSpace(page))
            {
                return null;
            }

            return PublicAddress.Anchor(page, request);
        }
    }
}
