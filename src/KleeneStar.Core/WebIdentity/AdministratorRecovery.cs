using KleeneStar.Model;
using KleeneStar.Model.Entities;
using KleeneStar.Model.Settings;
using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using WebExpress.WebCore.WebLog;

namespace KleeneStar.Core.WebIdentity
{
    /// <summary>
    /// The emergency door of an installation nobody can sign in to any more: while
    /// <see cref="AdministratorSettings.RecoverAccess"/> is set, every start restores the
    /// administrator account and prints a one-time link on the console that sets its password.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The account is made active, internal, tenant-free and a member of the administrators
    /// group again, or created anew when it is gone
    /// (<see cref="KleeneStarDbSeeder.RestoreAdministrator"/>). Its password is left alone, so
    /// whoever still knows it keeps signing in; the link is an ordinary reset link
    /// (<see cref="WebManager.ICredentialManager.IssuePasswordReset"/>): it works once, for
    /// <see cref="WebManager.ICredentialManager.ResetLifetime"/>, its issue is audited, and
    /// issuing it spends the open link of an earlier start.
    /// </para>
    /// <para>
    /// The link goes to the console only, never to the log file: the log says that the
    /// recovery ran and that the setting is still on. Replicas sharing a database each issue
    /// a link and spend the one before, so the setting belongs on one replica only.
    /// </para>
    /// </remarks>
    public static class AdministratorRecovery
    {
        /// <summary>
        /// How long the recovery waits for the sitemap, which the server builds while the
        /// applications start, before it prints the secret without the page address.
        /// </summary>
        public static readonly TimeSpan SitemapWait = TimeSpan.FromSeconds(30);

        /// <summary>
        /// The name of the setting that switches the recovery on, as it is written in a
        /// settings file.
        /// </summary>
        public static readonly string SettingName = $"Plugins:kleenestar.core:{AdministratorSettings.Section}:{nameof(AdministratorSettings.RecoverAccess)}";

        /// <summary>
        /// Restores the administrator account and prints the reset link, when the settings ask
        /// for it.
        /// </summary>
        /// <param name="settings">The settings of the administrator account, or null.</param>
        /// <param name="log">The log, or null.</param>
        /// <param name="sitemapWait">How long to wait for the sitemap; null waits <see cref="SitemapWait"/>.</param>
        /// <returns>
        /// The secret of the issued link, or <see langword="null"/> when the recovery is off or
        /// failed.
        /// </returns>
        public static string Run(AdministratorSettings settings, ILog log, TimeSpan? sitemapWait = null)
        {
            if (settings?.RecoverAccess != true)
            {
                return null;
            }

            log?.Warning($"The recovery of the administrator account is switched on ({SettingName}). Remove the setting once the account can be signed in to again.");

            AdministratorRestoreResult restored;

            using (var db = ModelHub.CreateDbContext())
            {
                restored = KleeneStarDbSeeder.RestoreAdministrator(db);
            }

            if (!restored.Restored)
            {
                log?.Error($"The administrator account cannot be recovered: it is gone and another account holds the user name '{KleeneStarDbSeeder.AdministratorUserName}'.");

                KleeneStarDbSeeder.WriteConsoleNotice
                (
                    "KleeneStar: the administrator account could not be recovered.",
                    $"  The account is gone and another account holds the user name '{KleeneStarDbSeeder.AdministratorUserName}'.",
                    $"  Rename that account in the database, then start again with {SettingName} set."
                );

                return null;
            }

            string secret;
            WebManager.CredentialResult result;

            using (CoreHub.AuditManager.BeginActivity(AuditOrigin.System, Guid.Empty, "kleenestar.host"))
            {
                result = CoreHub.CredentialManager.IssuePasswordReset(KleeneStarDbSeeder.AdministratorId, Guid.Empty, out secret);
            }

            if (!result.Succeeded)
            {
                log?.Error($"The reset link of the recovered administrator account could not be issued ({result.Outcome}).");

                return null;
            }

            log?.Info("The administrator account was recovered; a one-time reset link was printed on the console.");

            var link = BuildLink(secret, sitemapWait ?? SitemapWait);
            var expires = result.Reset.Expires.ToLocalTime().ToString("g", CultureInfo.InvariantCulture);

            KleeneStarDbSeeder.WriteConsoleNotice
            (
                "KleeneStar: the access to the administrator account was recovered.",
                restored.Login is null
                    ? "  The account has neither user name nor e-mail address to sign in with; give it one in the database."
                    : $"  Sign in as: {restored.Login}",
                link is null
                    ? $"  Open the page 'set password' with ?token={secret}"
                    : $"  Set a new password: {link}",
                $"  The link works once, until {expires}. The current password keeps working until it is used.",
                $"  Remove {SettingName} now; every start with it issues a new link.",
                "  Behind a proxy or in a container, keep the path and query and use the public address."
            );

            return secret;
        }

        /// <summary>
        /// Builds the address of the reset page carrying the secret.
        /// </summary>
        /// <remarks>
        /// The sitemap builds the address on <c>WebExpress:ExternalUri</c> when one is configured
        /// and on the listener binding otherwise. It is built while the applications start, so the
        /// recovery waits for it.
        /// </remarks>
        /// <param name="secret">The secret of the link.</param>
        /// <param name="wait">How long to wait for the sitemap.</param>
        /// <returns>The address, or <see langword="null"/> when the sitemap knows no reset page.</returns>
        private static string BuildLink(string secret, TimeSpan wait)
        {
            var watch = Stopwatch.StartNew();

            while (true)
            {
                string page = null;

                try
                {
                    page = CoreHub.GetUri<global::KleeneStar.Core.WWW.SetPassword.Index>()?.ToString();
                }
                catch (Exception)
                {
                    // the sitemap is not built yet
                }

                if (!string.IsNullOrWhiteSpace(page))
                {
                    return $"{Anchor(page)}?token={Uri.EscapeDataString(secret)}";
                }

                if (watch.Elapsed >= wait)
                {
                    return null;
                }

                Thread.Sleep(250);
            }
        }

        /// <summary>
        /// Places a page address the sitemap answered on the configured public address when it
        /// is relative.
        /// </summary>
        /// <param name="page">The page address.</param>
        /// <returns>The address, absolute where the public address allows it.</returns>
        private static string Anchor(string page)
        {
            if (Uri.TryCreate(page, UriKind.Absolute, out _))
            {
                return page;
            }

            var external = CoreHub.HttpServerContext?.ExternalUri;

            return Uri.TryCreate(external, UriKind.Absolute, out var root)
                ? root.GetLeftPart(UriPartial.Authority) + "/" + page.TrimStart('/')
                : page;
        }
    }
}
