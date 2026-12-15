using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebPermission;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using Microsoft.EntityFrameworkCore;
using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using WebExpress.WebCore.WebUri;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// The personal workspaces of the accounts: one per account, keyed by its user name and
    /// administered by its owner.
    /// </summary>
    /// <remarks>
    /// A personal workspace is an ordinary workspace whose <see cref="Workspace.OwnerId"/> names
    /// an account. It is created on request (the avatar menu offers it), never by a template:
    /// it starts with a document class and its home page, and its profiles let the installation's
    /// administrators administer it and every signed-in account read it. The owner administers it
    /// without a profile (<c>PermissionManager</c>), so editing the profiles cannot lock them out.
    /// </remarks>
    public static partial class PersonalWorkspaces
    {
        /// <summary>
        /// The longest key a workspace may have (the pattern of the workspace endpoint).
        /// </summary>
        public const int MaxKeyLength = 10;

        /// <summary>
        /// The longest name a workspace may have (the column).
        /// </summary>
        public const int MaxNameLength = 64;

        /// <summary>
        /// The policy every signed-in account holds on a personal workspace.
        /// </summary>
        public const string ReaderPolicy = "workspace_view_policy";

        /// <summary>
        /// Serializes the creation within this process; the unique index on the owner guards
        /// against a second replica.
        /// </summary>
        private static readonly object _gate = new();

        /// <summary>
        /// The characters a workspace key cannot carry.
        /// </summary>
        [GeneratedRegex(@"[^A-Za-z0-9-]+")]
        private static partial Regex InvalidKeyCharacters();

        /// <summary>
        /// A run of hyphens, which a cleaned key folds into one.
        /// </summary>
        [GeneratedRegex(@"-{2,}")]
        private static partial Regex HyphenRun();

        /// <summary>
        /// Returns the personal workspace of an account.
        /// </summary>
        /// <param name="identityId">The account.</param>
        /// <returns>The workspace, or null when the account has none (or nobody is named).</returns>
        public static Workspace Of(Guid identityId)
        {
            if (identityId == Guid.Empty || CoreHub.WorkspaceManager is null)
            {
                return null;
            }

            return RequestReadCache.Get(nameof(PersonalWorkspaces), identityId, () =>
                CoreHub.WorkspaceManager
                    .GetWorkspaces(new Query<Workspace>().Where(x => x.OwnerId == identityId))
                    .FirstOrDefault(), typeof(Workspace));
        }

        /// <summary>
        /// Returns the address of a workspace: its document overview, where its home page is.
        /// </summary>
        /// <param name="workspace">The workspace.</param>
        /// <returns>The address, or null without a workspace.</returns>
        public static IUri UriOf(Workspace workspace)
        {
            return workspace is null
                ? null
                : CoreHub.GetUri<global::KleeneStar.Core.WWW.Documents._workspacekey_.Index>()?
                    .BindParameters(new WorkspaceKeyParameter(workspace.Key));
        }

        /// <summary>
        /// Proposes the key of a personal workspace: the user name where it fits the pattern of
        /// a workspace key, otherwise the user name with every other character turned into a
        /// hyphen and cut to <see cref="MaxKeyLength"/> characters; a number is appended while
        /// the key is reserved or taken.
        /// </summary>
        /// <param name="userName">The user name of the account.</param>
        /// <param name="unavailable">Whether a key is reserved or taken.</param>
        /// <returns>The key.</returns>
        public static string ProposeKey(string userName, Func<string, bool> unavailable)
        {
            ArgumentNullException.ThrowIfNull(unavailable);

            var cleaned = HyphenRun().Replace(InvalidKeyCharacters().Replace(userName?.Trim() ?? "", "-"), "-").Trim('-');

            if (cleaned.Length > MaxKeyLength)
            {
                cleaned = cleaned[..MaxKeyLength].TrimEnd('-');
            }

            // a key has at least two characters
            if (cleaned.Length < 2)
            {
                cleaned = ("u" + cleaned).PadRight(2, '0');
            }

            var candidate = cleaned;

            for (var number = 2; unavailable(candidate); number++)
            {
                var suffix = number.ToString(CultureInfo.InvariantCulture);
                var stem = cleaned[..Math.Min(cleaned.Length, MaxKeyLength - suffix.Length)].TrimEnd('-');

                candidate = stem + suffix;
            }

            return candidate;
        }

        /// <summary>
        /// Proposes the key of a personal workspace against the stored workspaces and the
        /// reserved keys (<see cref="ProposeKey(string, Func{string, bool})"/>).
        /// </summary>
        /// <param name="userName">The user name of the account.</param>
        /// <returns>The key.</returns>
        public static string ProposeKey(string userName)
        {
            return ProposeKey(userName, IsKeyUnavailable);
        }

        /// <summary>
        /// Proposes the name of a personal workspace against the stored workspaces
        /// (<see cref="ProposeName(Identity, Func{string, bool})"/>).
        /// </summary>
        /// <param name="identity">The account.</param>
        /// <returns>The name.</returns>
        public static string ProposeName(Identity identity)
        {
            return ProposeName(identity, IsNameTaken);
        }

        /// <summary>
        /// Proposes the name of a personal workspace: the display name of the account, followed
        /// by the user name where another workspace already carries it.
        /// </summary>
        /// <param name="identity">The account.</param>
        /// <param name="taken">Whether a name is taken.</param>
        /// <returns>The name.</returns>
        public static string ProposeName(Identity identity, Func<string, bool> taken)
        {
            ArgumentNullException.ThrowIfNull(identity);
            ArgumentNullException.ThrowIfNull(taken);

            var display = string.IsNullOrWhiteSpace(identity.Name) ? identity.UserName : identity.Name.Trim();
            var candidate = Cut(display);

            if (!taken(candidate))
            {
                return candidate;
            }

            candidate = Cut($"{display} ({identity.UserName})");

            for (var number = 2; taken(candidate); number++)
            {
                var suffix = $" {number.ToString(CultureInfo.InvariantCulture)}";

                candidate = Cut($"{display} ({identity.UserName})", MaxNameLength - suffix.Length) + suffix;
            }

            return candidate;
        }

        /// <summary>
        /// Creates the personal workspace of an account, or returns the one it has.
        /// </summary>
        /// <param name="identityId">The account.</param>
        /// <param name="culture">The language its home page is written in; null is the installation's.</param>
        /// <returns>The personal workspace, or null when the account is unknown, inactive or has no user name.</returns>
        public static Workspace Create(Guid identityId, CultureInfo culture = null)
        {
            var identity = identityId == Guid.Empty ? null : CoreHub.IdentityManager.GetIdentity(identityId);

            if (identity is null || identity.State != IdentityState.Active || string.IsNullOrWhiteSpace(identity.UserName))
            {
                return null;
            }

            Workspace workspace;

            lock (_gate)
            {
                if (Read(identityId) is { } existing)
                {
                    return existing;
                }

                var id = Guid.NewGuid();

                workspace = new Workspace(id)
                {
                    Key = ProposeKey(identity.UserName, IsKeyUnavailable),
                    Name = ProposeName(identity, IsNameTaken),
                    Description = "",
                    // without a host (a test fixture) there is no icons directory to write to
                    Icon = CoreHub.HttpServerContext is null ? null : CoreHub.GenerateIcon(id),
                    State = WorkspaceState.Active,
                    AccessModifier = WorkspaceAccessModifier.Public,
                    OwnerId = identityId,
                    CreatorId = identityId
                };

                try
                {
                    CoreHub.WorkspaceManager.Add(workspace);
                }
                catch (DbUpdateException)
                {
                    // another replica created it in the meantime
                    return Read(identityId);
                }

                // the store refuses a key it already carries without saying so
                if (Read(identityId) is not { } stored || stored.Id != id)
                {
                    return Read(identityId);
                }
            }

            var scopeId = workspace.Id.ToString();

            CoreHub.PermissionManager.Assign(PermissionScope.Workspace, scopeId, Model.Entities.Group.AdministratorsId, WorkspacePermissionDefaults.AdminPolicy);
            CoreHub.PermissionManager.Assign(PermissionScope.Workspace, scopeId, Model.Entities.Group.AuthenticatedId, ReaderPolicy);

            CoreHub.WorkspaceManager.EnsureHome(workspace.Id, identityId, culture);
            CoreHub.WorkspaceManager.RecordVisit(identityId, workspace.Id);

            return CoreHub.WorkspaceManager.GetWorkspace(workspace.Id) ?? workspace;
        }

        /// <summary>
        /// Reads the personal workspace of an account from the store, past the request's cache.
        /// </summary>
        /// <param name="identityId">The account.</param>
        /// <returns>The workspace, or null.</returns>
        private static Workspace Read(Guid identityId)
        {
            return CoreHub.WorkspaceManager
                .GetWorkspaces(new Query<Workspace>().Where(x => x.OwnerId == identityId))
                .FirstOrDefault();
        }

        /// <summary>
        /// Determines whether a key is reserved by the application or carried by a workspace.
        /// </summary>
        /// <param name="key">The key.</param>
        /// <returns>True when the key cannot be used.</returns>
        private static bool IsKeyUnavailable(string key)
        {
            return WorkspaceManager.ReservedWorkspaceKeys.Contains(key.ToLowerInvariant())
                || CoreHub.WorkspaceManager.GetWorkspaces(new Query<Workspace>().WhereEqualsIgnoreCase(x => x.Key, key)).Any();
        }

        /// <summary>
        /// Determines whether a workspace carries a name.
        /// </summary>
        /// <param name="name">The name.</param>
        /// <returns>True when the name is taken.</returns>
        private static bool IsNameTaken(string name)
        {
            return CoreHub.WorkspaceManager.GetWorkspaces(new Query<Workspace>().WhereEqualsIgnoreCase(x => x.Name, name)).Any();
        }

        /// <summary>
        /// Cuts a text to a length.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="length">The longest result.</param>
        /// <returns>The text, at most <paramref name="length"/> characters long.</returns>
        private static string Cut(string text, int length = MaxNameLength)
        {
            text = text?.Trim() ?? "";

            return text.Length <= length ? text : text[..length].TrimEnd();
        }
    }
}
