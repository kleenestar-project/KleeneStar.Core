using Microsoft.Extensions.Configuration;
using System;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// The settings of the second factor (<c>Plugins:kleenestar.core:SecondFactor</c>).
    /// </summary>
    public sealed class SecondFactorSettings
    {
        /// <summary>
        /// The section inside the plugin settings.
        /// </summary>
        public const string Section = "SecondFactor";

        /// <summary>
        /// The setting the key is taken from when the section names none.
        /// </summary>
        public const string SigningKeySetting = "WebExpress:Authentication:SigningKey";

        /// <summary>
        /// Gets or sets the Base64 key (at least 256 bits) the secrets of the authenticator apps
        /// are encrypted with. Without one the key that signs the sign-ins is used.
        /// </summary>
        /// <remarks>
        /// An installation that replaces its signing key enters the former one here; without it
        /// the stored secrets cannot be read any more, and every account needs a recovery code
        /// or a reset. The word <c>secret</c> in the name keeps the value out of the startup log.
        /// </remarks>
        public string SecretKey { get; set; }

        /// <summary>
        /// Returns the key in force.
        /// </summary>
        /// <returns>The key, or <see langword="null"/> when none is configured or readable.</returns>
        public byte[] GetKey()
        {
            return Decode(SecretKey);
        }

        /// <summary>
        /// Reads the settings.
        /// </summary>
        /// <param name="pluginSettings">The settings of the plugin, or null.</param>
        /// <param name="configuration">The settings of the server, or null.</param>
        /// <returns>The settings; a missing key is the signing key.</returns>
        public static SecondFactorSettings From(IConfiguration pluginSettings, IConfiguration configuration)
        {
            var settings = new SecondFactorSettings();

            pluginSettings?.GetSection(Section).Bind(settings);

            if (string.IsNullOrWhiteSpace(settings.SecretKey))
            {
                settings.SecretKey = configuration?[SigningKeySetting];
            }

            return settings;
        }

        /// <summary>
        /// Decodes a configured key.
        /// </summary>
        /// <param name="text">The configured text.</param>
        /// <returns>The key, or <see langword="null"/>.</returns>
        private static byte[] Decode(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            try
            {
                var key = Convert.FromBase64String(text.Trim());

                return key.Length >= 32 ? key : null;
            }
            catch (FormatException)
            {
                return null;
            }
        }
    }
}
