using Microsoft.Extensions.Configuration;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// The settings of the sign-in (<c>Plugins:kleenestar.core:Authentication</c>). The identity
    /// providers of the same section are read by
    /// <see cref="WebIdentity.OpenIdConnectAuthenticationSource.RegisterConfigured"/>.
    /// </summary>
    public sealed class AuthenticationSettings
    {
        /// <summary>
        /// The section inside the plugin settings.
        /// </summary>
        public const string Section = "Authentication";

        /// <summary>
        /// Gets or sets whether the accounts sign in at an identity provider only. No password is
        /// accepted then, neither one kept here nor one a directory checks, except the one of the
        /// administrator account of the installation, which stays the way in when the identity
        /// provider does not answer. Off by default.
        /// </summary>
        public bool RequireIdentityProvider { get; set; }

        /// <summary>
        /// Reads the settings.
        /// </summary>
        /// <param name="pluginSettings">The settings of the plugin, or null.</param>
        /// <returns>The settings. Never null.</returns>
        public static AuthenticationSettings From(IConfiguration pluginSettings)
        {
            var settings = new AuthenticationSettings();

            pluginSettings?.GetSection(Section).Bind(settings);

            return settings;
        }
    }
}
