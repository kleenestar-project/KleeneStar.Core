# Authentication: internal and external accounts

An account (`Identity`) is either **internal** - this installation keeps its password - or
**external** - a source outside the installation owns its credentials. Which one it is, is the
account's `AuthenticationSource`: `null` for internal, otherwise the key of a registered source.

## Sources

There is no enum of sources. `AuthenticationSourceManager` is an open registry, like the object
kinds and renderers: it finds every public sealed source with a public parameterless constructor of
any plugin (the core's internal source, `local`), and a plugin registers its own
`IAuthenticationSource`:

| Member | Meaning |
|---|---|
| `Key` | What the accounts store in `AuthenticationSource`. `local` is stored as `null`. |
| `IsExternal` | The credentials are owned elsewhere: no password is set, changed or reset here. |
| `AcceptsPassword` | The sign-in form's password is checked by this source (a directory: yes; an identity provider the browser is sent to: no). |
| `Provisions` | A sign-in that stands for no stored account creates one. |
| `VerifyPassword` | Checks an offered password; asked only when `AcceptsPassword`. |

**An account whose key names no registered source signs in by no means.** The renderer catalog
falls back to a default for an unknown key; this one must not, because the only fallback would be
the internal password check of an account whose password was never kept here.

## Signing in with a password

`/api/1/session` asks `ICredentialManager.Authenticate(login, password)`: the account is found by
user name or e-mail (active accounts only), and its source verifies the password. A refused
attempt costs a hash verification whatever the reason, so the answer time does not tell an
unknown name from a known one. The framework's per-name lockout and the audit's `SignInFailed`
apply unchanged.

The hash is ASP.NET's `PasswordHasher` (`KleeneStar.Model/IdentityPassword`), the format
WebExpress's own `LocalIdentityProvider` verifies. A hash that asks to be refreshed is rewritten on
the next successful sign-in.

## Setting a password

- **The owner** changes it on the profile's security page, in the framework's password dialog
  (`ProfilePasswordModalFragment`, a `ControlDataModalPasswordChange` opened by the card
  `ProfilePasswordFragment`), proving the current one. The dialog posts
  `{ currentPassword, newPassword, confirmPassword }` to `/api/1/profile/password`, a
  `RestApiPasswordChange` (WebApp): the framework checks the repetition and the length and locks
  the change for 15 minutes after five wrong current passwords (in the memory of the node); the
  endpoint applies the password rules (`ICredentialManager.ValidatePassword`) and stores through
  `ICredentialManager.ChangePassword`, which checks the current password again in the same step.
  Callers of earlier releases keep working: `PUT` and `PATCH` are kept beside `POST`, and the
  framework reads JSON or form data with field names in any case (`CurrentPassword`); they get
  the framework's answer back, and a password in the query of the address is refused.
  A refusal names its field, a success reloads the page with a toast. An external account sees
  where its password is managed instead.
- **An administrator** cannot see or choose a password. With no mail delivery, they issue a
  **one-time link** (identity table -> *Create password link*, `/api/1/identities/passwordresets`).
  It is shown once, valid for 24 hours, spent by its first use, and issuing a new one spends the
  open one. Only the SHA-256 of its 256-bit secret is stored (`PasswordReset`).
- **The link** opens `/kleenestar/setpassword?token=...`, which sets the password without a
  sign-in (`/api/1/password/reset`): the secret is the authorization. Its address is
  `WebExpress:ExternalUri` when that is configured; otherwise the origin the administrator's
  browser used (scheme and `Host` header), because the listener binding - `0.0.0.0` in the
  container - is nobody's address from outside.

Rules (`ICredentialManager.ValidatePassword`): 8 to 256 characters, not the account's user name,
e-mail address or display name.

The credential columns (`PasswordHash`, `PasswordChanged`, `PasswordChangeRequired`,
`ExternalSubject`) are written by the dedicated `ModelHub` methods alone; an ordinary identity
update leaves them untouched. Moving an account to another source drops its hash and its subject.

## The administrator of a fresh database

The base seed creates `admin` (`KleeneStarDbSeeder.AdministratorId`) with the settings of
`Plugins:kleenestar.core:Administrator` (`Model/Settings/AdministratorSettings`):

- **Initial password**: `InitialPassword` when configured (the Docker installer generates one into
  `.env`); otherwise `KleeneStarDbSeeder.CreateAdministratorPassword`: 20 random letters and digits
  in a `Release` build (`#if RELEASE`), `kleenestar` in every other configuration. A generated
  password is printed on the console (`KleeneStarDbSeeder.WriteConsoleNotice`), never to the log
  file; a configured one is not printed. A configured password longer than 256 characters
  (`IdentityPassword.MaximumLength`, the limit of every sign-in) fails the start before the account
  is created, with a message naming the setting.
- **Required change**: `RequirePasswordChange` (left out: `true` in a `Release` build) stores
  `Identity.PasswordChangeRequired`. `PageGuardFragment` then redirects every page of the core
  application to the profile's security page (`MustChangePassword`; the security page and the reset
  page are exempt), where `ProfilePasswordChangeRequiredFragment` says why and the password dialog
  opens by itself (`AutoShow`) with the reason. The owner's change (`ChangePassword`) and a used
  reset link clear the mark only with a new password: a change to the current password is refused
  (`password.validation.unchanged`), and a reset link that sets it again is spent but keeps the
  mark (a refusal would leave the link open and let its holder test guesses of the current
  password). A rehash and an ordinary update keep the mark.
  The REST API is not held: whoever knows the password could change it there just the same, so
  the mark is about the password not staying, not about access. The portal does not hold either.
- **Recovery**: while `RecoverAccess` is set, every start (`WebIdentity/AdministratorRecovery`,
  last step of `KleeneStarApplication.Run`) restores the account through
  `KleeneStarDbSeeder.RestoreAdministrator` (active, internal, no tenant, member of the
  administrators group, which is created when gone; a deleted account is created anew without a
  password, refused when another account took the user name) and issues an ordinary reset link,
  printed on the console with the page address once the sitemap answers, together with what the
  account signs in with (`AdministratorRestoreResult.Login`): a renamed account keeps its user
  name; one without gets `admin` back while that is free and signs in by e-mail otherwise. The password is left
  alone, so a forgotten switch costs nothing but the open link; replicas each spend the previous
  link, so set it on one only. Docker: `KLEENESTAR_ADMIN_RECOVER=true docker compose up -d`.

## External sign-in

`ICredentialManager.SignInExternal(source, claims)` answers the stored account an external sign-in
stands for:

1. the account with that source and `ExternalSubject`;
2. otherwise the one account an administrator created for that source that has no subject yet,
   when the source vouches for its e-mail address (`email_verified`) - the subject is then bound;
3. otherwise a new account, when the source provisions;
4. otherwise nobody.

An internal account is never matched by name or e-mail - that would hand an account of this
installation to whoever controls a directory entry of the same name. For the same reason the
session resolves a token by its id only.

OpenID Connect sources are configured (see the settings readme) and registered at start by
`OpenIdConnectAuthenticationSource`, which rides WebExpress's authorization-code flow and answers
the stored account from `MapIdentity`, so the issued token carries the stored id.

The framework's login controls (`ControlLogin`, so the welcome page and the login dialog) offer a
*sign in with ...* button per OpenID Connect provider registered for the application, labelled with
the source's configured `Name` (handed over as the provider's `DisplayName`). The flow returns the
browser to the page it started on; a refused sign-in comes back with `?wx-auth-error` and the
control says so. The providers are registered for the **core** application only, so the portal's
login dialog shows none.

## Keeping a sign-in alive

The access credential is renewed by WebExpress (`webexpress.webui.session.js`, on every page): login
and refresh leave the readable hint cookie `wx-auth-renew` (`__Host-` over https) with
`<application>:<access deadline>`, and the script calls `POST /api/auth/refresh` shortly before it,
under a Web Lock across tabs, and reloads a page rendered after the deadline once. KleeneStar's own
`sessionrefresh.js` and the `kleenestar.session` meta it read are gone (2026-10-29): two renewers
presenting the same single-use refresh credential would end the grant as a replay. *Stay signed
in* is the login controls' checkbox; without it the cookies live for the browser session.

## Personal access tokens and their scopes

A read-only token is refused on every request that is no read. An endpoint every request of which
is a `POST`, such as the MCP server's, carries `[TokenScoped]` (`WebAttribute/TokenScopedAttribute`)
and judges the scopes itself, through `IAccessTokenManager.GetCurrentToken`; no other endpoint may
carry it. The scopes are the constants of `AccessTokenScope`; `read:structure` covers reading
workspaces, classes, fields, service levels, accounts and grants.

## Confirming privileged actions

WebExpress refuses a privileged action (`IPrivilegedAction`, required by `[Elevation<T>]` or
`IElevationManager.Demand`) until the signed-in user confirms it, much like UAC (WebCore user
guide, *Privileged actions*). Every setting page requires the framework's `ManageSettingsAction`:
the user enters the password again before the settings open, and the confirmation covers every
setting page until it is given up (the bar on the setting pages) or after a pause of 15 minutes.
A navigation without a confirmation is answered with the WebApp's prompt page (inherited by
`WebIdentity/IdentityProvider`); a control's request is prompted for by the WebUI transport.

- **The password** is checked by `WebIdentity/AccountPasswordElevationVerifier`, which replaces the
  framework's `password` method: that one asks the application's local identity providers, and
  KleeneStar's provider lists no accounts. It resolves the stored account by the identity's id,
  serves active accounts whose source `AcceptsPassword` (internal and LDAP) and asks
  `IAuthenticationSource.VerifyPassword`. The framework throttles failed proofs per identity.
- **OpenID Connect accounts** have no password here, so they cannot confirm a `Credential` action:
  an installation whose administrators sign in only that way sets
  `WebExpress:Security:ElevateSettings` to `false` (or adds a verifier). The pause is
  `WebExpress:Security:ElevateSettingsLifetime` in seconds (at most 3600).
- **Personal access tokens** never confirm anything: an endpoint automation has to reach must not
  be marked privileged. KleeneStar marks no endpoint of its own yet; the setting pages' REST
  endpoints are guarded by their authorization only.
- **Audit**: `AuditManager.ConnectSecurity` records the framework's `IElevationManager.Audited`
  steps as `Elevated`, `ElevationFailed` (wrong proof, or a stale or foreign challenge) and
  `ElevationDropped`, with action, subject and method as deltas. A challenge and each use of a
  confirmation stay in the framework's log. The proof reaches neither.

## LDAP and Active Directory

Directories are a plugin, not part of the core: `KleeneStar.Ldap` registers one source per
configured directory (`Plugins:kleenestar.ldap:Directories`) with `AcceptsPassword = true`, so
the password sign-in above checks the directory. The protocol dependency
(System.DirectoryServices.Protocols) ships with the plugin only. See
`KleeneStar.Ldap/docs/kleenestar.ldap.md`.

## Who administers accounts

The permission model's chains start at a workspace; an account belongs to none. Until there is an
installation scope, the account administrators are the active members of the administrators
group (`Group.AdministratorsId`, the seeded `Admin`), checked by `AccountAuthorization`. It gates
reset links and every write of `/api/1/identities`, and fails closed.

## Audit

`PasswordChanged` (actor: the owner, or nobody for a link) and `PasswordResetIssued` (actor: the
administrator, or the system for the recovery link) are recorded; neither a password nor a secret
reaches the log.

## Known gaps

- A changed password does not revoke credentials already issued; they expire with their lifetime.
- No two-factor authentication, no self-service "forgot password" (there is no mail delivery).
