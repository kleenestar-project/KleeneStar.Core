using WebExpress.WebApp.WebData;
using WebExpress.WebCore.WebEndpoint;

namespace KleeneStar.Core.WebControl
{
    /// <summary>
    /// Gives the Kanban boards of a ViewState the WQL service their board and swimlane
    /// settings dialogs ask for suggestions, history and validation while a filter is typed.
    /// </summary>
    /// <remarks>
    /// The framework's board hands a service named <c>wql</c> to the filter prompt of its
    /// settings dialog; without one that prompt only highlights. A board bound to a ViewState
    /// emits no service islands of its own and takes the service from its ViewState, so the
    /// service is declared there. It names the WQL endpoint of the view's search bar, since
    /// the board filter is evaluated over the same items. It is added after the ViewState's
    /// other services: <see cref="TabBoardViewState"/> binds the first one to its tab.
    /// </remarks>
    internal static class BoardFilterService
    {
        /// <summary>
        /// The name of the service the framework's board reads.
        /// </summary>
        public const string Name = "wql";

        /// <summary>
        /// Adds the WQL service of the given endpoint to a ViewState.
        /// </summary>
        /// <typeparam name="TWql">The WQL prompt endpoint the board filters are checked against.</typeparam>
        /// <param name="viewState">The ViewState of the boards.</param>
        public static void Add<TWql>(IViewState viewState)
            where TWql : IEndpoint
        {
            viewState.ServiceFactories.Add(_ => DataServiceDescriptor.Rest(Name)
                .WithBaseUri(CoreHub.GetUri<TWql>()?.ToString())
                .WithMethod("GET"));
        }
    }
}
