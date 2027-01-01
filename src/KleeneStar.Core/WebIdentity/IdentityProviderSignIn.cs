using System.Linq;
using System.Text.Json;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebIdentity;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebIdentity
{
    /// <summary>
    /// Tells a page that shows a sign-in that the accounts sign in at an identity provider only
    /// (<see cref="WebManager.AuthenticationSettings.RequireIdentityProvider"/>).
    /// </summary>
    /// <remarks>
    /// The sign-in is the framework's control, which offers user name and password first. The
    /// script <c>kleenestar.core.signin.js</c> reads the meta tag written here, puts the identity
    /// providers in front and folds the password away as the emergency access. This is about what
    /// is offered; what is accepted is decided by
    /// <see cref="WebManager.IAuthenticationSourceManager.AcceptsPassword"/>.
    /// </remarks>
    public static class IdentityProviderSignIn
    {
        /// <summary>
        /// The name of the meta tag carrying the identity providers. It has to match the name the
        /// script reads.
        /// </summary>
        public const string MetaName = "kleenestar.signin.providers";

        /// <summary>
        /// Gets whether the accounts sign in at an identity provider only.
        /// </summary>
        public static bool IsRequired => CoreHub.AuthenticationSettings.RequireIdentityProvider;

        /// <summary>
        /// Writes the identity providers into the head of a page that shows a sign-in. Writes
        /// nothing while passwords are accepted, and nothing without a provider: the password of
        /// the administrator is the only way in then and must not be folded away.
        /// </summary>
        /// <remarks>
        /// The providers are the core's for the portal as well: both applications accept each
        /// other's sign-in, and an identity provider knows the callback of the core only. The
        /// script sets the page to return to, because it knows the address the browser shows.
        /// </remarks>
        /// <param name="request">The request.</param>
        /// <param name="visualTree">The page.</param>
        public static void Announce(IRequest request, IVisualTreeControl visualTree)
        {
            if (!IsRequired || CoreHub.ApplicationContext is null)
            {
                return;
            }

            var providers = CoreHub.ComponentHub?.IdentityProviderManager?
                .GetProviders(CoreHub.ApplicationContext)
                .OfType<OpenIdConnectIdentityProvider>()
                .Select(x => new
                {
                    label = I18N.Translate(request, x.DisplayName),
                    uri = x.CreateLoginUri(CoreHub.ApplicationContext, "/", "/")
                })
                .ToList();

            if (providers is { Count: > 0 })
            {
                visualTree?.AddMeta(MetaName, JsonSerializer.Serialize(providers));
            }
        }
    }
}
