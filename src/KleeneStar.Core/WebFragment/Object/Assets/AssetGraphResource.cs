using WebExpress.WebApp.WebData;

namespace KleeneStar.Core.WebFragment.Object.Assets
{
    /// <summary>
    /// The type-safe identity of the asset graph resource shared inside the graph tab's
    /// <see cref="WebExpress.WebApp.WebControl.ControlViewState"/>: the graph renders it
    /// while the search and the quickfilter write into the state it maps onto the endpoint's
    /// <c>q</c> and <c>f</c> parameters.
    /// </summary>
    public sealed class AssetGraphResource : IDataResource
    {
    }
}
