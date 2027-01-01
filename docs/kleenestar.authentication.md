
![KleeneStar](https://raw.githubusercontent.com/kleenestar-project/.github/main/docs/assets/img/banner.png)

# Authentication: internal and external accounts

An account (`Identity`) is either **internal** - this installation keeps its password - or
**external** - a source outside the installation owns its credentials. Which one it is, is the
account's `AuthenticationSource`: `null` for internal, otherwise the key of a registered source.

## Sources

There is no enum of sources. `AuthenticationSourceManager` is an open registry, like the object
kinds and renderers: it finds every public sealed source with a public parameterless constructor of
any plugin (the core's internal source, `local`), and a plugin registers its own
`IAuthenticationSource`:

|Member            |Meaning
|------------------|-------------------------------------------------------------------------
|`Key`             |What the accounts store in `AuthenticationSource`. `local` is stored as `null`.
|`IsExternal`      |The credentials are owned elsewhere: no password is set, changed or reset here.
|`AcceptsPassword` |The sign-in form's password is checked by this source (a directory: yes; an identity provider the browser is sent to: no).
|`Provisions`      |A sign-in that stands for no stored account creates one.
|`VerifyPassword`  |Checks an offered password; asked only when `AcceptsPassword`.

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

## The second factor

An internal account can have a second factor: a one-time code of an authenticator app (TOTP, RFC
6238: HMAC-SHA-1, six digits, 30 seconds) and ten recovery codes. `ISecondFactorManager` owns it;
no package is involved (`WebIdentity/TimeBasedCode`), and the QR code is WebExpress's barcode
control. Accounts of an external source have none here (`Applies`): their source owns the sign-in,
and an account that changes its source loses its second factor with its password.

**`/api/1/session` issues no credentials before the code was accepted.** The password is checked
first and a wrong one is answered without a word about the second factor. A right one without a
valid code is answered with 401 and what is missing:

```
{ "success": false, "message": "...", "secondFactor": { "step": "code" } }
{ "success": false, "message": "...", "secondFactor": { "step": "setup", "secret": "...", "uri": "otpauth://...", "setup": "..." } }
```

The client sends the same sign-in again with `code`, and with `setup` where it set one up. Nothing is kept between the two requests, so
there is no half signed-in state to protect. The sign-in is the one place credentials are issued
(`Session.EstablishIdentity`); a new way to sign an internal account in has to ask there too. In
the browser `kleenestar.core.secondfactor.js` answers the question for every login control of core
and portal: a middleware of the WebExpress transport that shows the dialog
(`kleenestar.core.secondfactor.dialog.js`) and repeats the request. The portal embeds the same
files, because an include reaches the pages of its own application only.

- **Each code works once**: the time step of an accepted code is stored (`SecondFactor.LastStep`)
  and only a later one is accepted. The step before and after the current one is tolerated.
- **Attempts are counted before the code is looked at**, in one statement guarded by
  `SecondFactor.Revision`, so requests sent together share no attempt. After five wrong codes the
  check is locked for 15 minutes, then for twice as long with every further five, 24 hours at
  most; an accepted code ends the count. Setting up and confirming privileged actions count too.
  Whoever knows the password can keep the check locked; an administrator's reset ends that.
- **Stored** are the secret, encrypted with AES-GCM and bound to its account
  (`WebIdentity/SecondFactorSecret`), and the recovery codes as PBKDF2 hashes. The key is derived
  from `Plugins:kleenestar.core:SecondFactor:SecretKey`, without one from the signing key.
  **An installation that replaces its signing key enters the former one as `SecretKey` first**;
  otherwise no code is accepted any more, and only recovery codes and a reset lead back in.
- **Profile, Security** (`/api/1/profile/secondfactor`): `POST` begins a setup, `PUT` confirms it
  with a first code and answers the recovery codes the only time, `PATCH` renews them, `DELETE`
  removes the second factor. All but the confirmation demand `ManageSecondFactorAction` (the
  password, or a code once there is a second factor). A setup that was begun changes nothing until
  it is confirmed, so the former device works until the new one does.
- **One setup at a time**: a new one replaces the one that waits, and each has a name
  (`SecondFactorSetup.Id`, derived from the stored ciphertext) that the confirmation sends along.
  A code for another setup than the waiting one belongs to a QR code that is void, in a second
  window for example. It is answered as `Superseded` and costs no attempt: the profile gets 409 and
  says to begin again, a sign-in shows the new QR code at once, or asks for a code when the setup
  was completed elsewhere.
- **The QR code** holds 271 bytes: WebExpress's encoder ends at version 10, and the dialog draws it
  with the error correction level `L`. `TimeBasedCode.ToUri` shortens the name of the installation,
  then the one of the account, until the address fits (`MaximumUriLength`); both only label the
  entry in the app.

### Getting back in without the device

1. **A recovery code** in place of the code, once each.
2. **An administrator** resets the second factor in the table of accounts
   (`POST /api/1/identities/secondfactors`): confirmed by `ResetSecondFactorAction`, never the
   administrator's own, and it ends the sessions of the account.
3. **The emergency link** of `Administrator:RecoverAccess`, for the account `admin`: the start
   removes nothing, using the link does (`PasswordReset.RemovesSecondFactor`). An ordinary reset
   link sets the password only - otherwise a mailbox would be enough to get past the second factor.

### Demanding it

Administrators switch it on in the settings (page *Sign-in* beside the accounts, `/api/1/signinpolicy`, one row
`SignInPolicy`). An internal administrator needs a second factor first, which proves that codes
work here (clock, key) before everybody depends on them. Switching it on ends the sessions of the
internal accounts without one (`IIdentitySessionManager.RevokeAll`; `Accepts` ends one that was
not listed yet); they set it up during the next sign-in and hold no session before that. While it
is demanded it can be moved to another device but not removed. The change is confirmed like the
settings themselves, and a personal access token cannot make it.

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
update leaves them untouched. Moving an account to another source drops its hash and its subject, and
the link to the identity provider that maintained it (`ScimLink`).

## The administrator of a fresh database

The base seed creates `admin` (`KleeneStarDbSeeder.AdministratorId`) with the settings of
`Plugins:kleenestar.core:Administrator` (`Model/Settings/AdministratorSettings`):

- **Initial password**: `InitialPassword` when configured (the Docker installer generates one into
  `.env`); otherwise `KleeneStarDbSeeder.CreateAdministratorPassword`: 20 random letters and digits
  in a `Release` build (`#if RELEASE`), `kleenestar` in every other configuration. A generated
  password is printed on the console (`KleeneStarDbSeeder.WriteConsoleNotice`) once, by the start
  that creates the database, never to the log file; a configured one is not printed. A configured password longer than 256 characters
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
  Nothing outlives such a password, though: no access token is created while the mark stands
  (`Profile/Tokens`), and the change, by its owner or a reset link, ends every other session of the
  account.
- **Recovery**: while `RecoverAccess` is set, every start (`WebIdentity/AdministratorRecovery`,
  last step of `KleeneStarApplication.Run`) restores the account through
  `KleeneStarDbSeeder.RestoreAdministrator` (active, internal, no tenant, member of the
  administrators group, which is created when gone; a deleted account is created anew without a
  password, refused when another account took the user name) and issues an ordinary reset link,
  printed on the console with the page address once the sitemap answers, together with what the
  account signs in with (`AdministratorRestoreResult.Login`): a renamed account keeps its user
  name; one without gets `admin` back while that is free and signs in by e-mail otherwise. The password is left
  alone, so a forgotten switch costs nothing but the open link; replicas each spend the previous
  link, so set it on one only. Unlike an ordinary link it also removes the second factor of the
  account, when it is used. Docker: `KLEENESTAR_ADMIN_RECOVER=true docker compose up -d`.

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
login dialog shows none, unless the identity provider is required.

### Requiring the identity provider

`Plugins:kleenestar.core:Authentication:RequireIdentityProvider` (`AuthenticationSettings`, off by
default) makes the identity providers the only way to sign in. One question decides it,
`IAuthenticationSourceManager.IsPasswordClosed(account)`: the source of the account checks a password
(internal or a directory) and the account is not the administrator of the installation. That one is
told by its id (`KleeneStarDbSeeder.AdministratorId`), never by the name `admin`, which another
account could carry. Whatever takes a password asks `AcceptsPassword` or `ManagesPassword` of the same
manager, never the flag of the source alone:

- **The sign-in** refuses the account like a wrong password, at the same cost.
- **Sessions** that began with a password end with the next request or renewal (`SessionManager.Accepts`).
  The renewal removes the cookies of the browser, the grant itself is not revoked: a browser that did
  not try to renew in the meantime is signed in again when the setting is taken back.
- **Password links** are not issued, and an open one sets nothing. The administrator still gets one,
  so `Administrator:RecoverAccess` works.
- **Personal access tokens** keep working. They are no sign-in; whoever wants them gone revokes them.

A setting without a registered provider is logged as a warning and stays in force, so a mistake in
one entry does not open the passwords again.

The sign-in is drawn by the framework, which offers the password first. Every place that shows one
calls `WebIdentity/IdentityProviderSignIn.Announce`, which names the providers in the meta tag
`kleenestar.signin.providers`; `kleenestar.core.signin.js` puts them in front and folds the password
away as *Emergency access*. The portal embeds the same script. Its links run the core's flow and
return to the portal, because both applications accept each other's sign-in
(`WebExpress:Authentication:ApplicationGroups`) and the provider knows the callback of the core only.

## Keeping a sign-in alive

The access credential is renewed by WebExpress (`webexpress.webui.session.js`, on every page): login
and refresh leave the readable hint cookie `wx-auth-renew` (`__Host-` over https) with
`<application>:<access deadline>`, and the script calls `POST /api/auth/refresh` shortly before it,
under a Web Lock across tabs, and reloads a page rendered after the deadline once. KleeneStar's own
`sessionrefresh.js` and the `kleenestar.session` meta it read are gone (2026-10-29): two renewers
presenting the same single-use refresh credential would end the grant as a replay. *Stay signed
in* is the login controls' checkbox; without it the cookies live for the browser session.

## Locking or disabling an account

An account that leaves `Active` loses everything it was signed in with, whoever changes the state
(an administrator, the LDAP synchronization, an identity provider through SCIM).
`ModelHub.Update(Identity)` writes `Identity.CredentialsRevoked` with the state, and
`IdentityManager.Update` then ends the sessions (`IIdentitySessionManager.RevokeAll`) and revokes
the personal access tokens (`IAccessTokenManager.RevokeAll`).

The mark is what makes it lasting: `SessionManager.Accepts` refuses every credential whose sign-in
began at or before it (`SessionCredential.Issued`; a renewal keeps the beginning), so neither a
session no list knew nor a token whose row could not be written comes back when the account is
active again. An account disabled before the mark existed gets it when it is activated. The mark is
never taken from a caller and never leaves through the API.

## Personal access tokens and their scopes

A token acts without a sign-in, so an account with a second factor confirms every new one with a
code of its own (`CreateTokenAction`, `MultiFactor`, single use), and a token cannot create
another. An account without a second factor creates tokens as before. Tokens that exist keep
working when the second factor is set up or demanded; whoever wants them gone revokes them.

A token is never changed, neither its name nor its scopes nor its end: it is created, revoked and,
once revoked or expired, deleted. The endpoint refuses every `PUT` and `PATCH` (`403`). One created
without a date never expires (`AccessToken.Expires` is `null`) as long as
`WebExpress:Authentication:MaximumPersonalAccessTokenLifetime` is a hundred years or more, which the
shipped settings say; the signed token itself then carries an end a hundred years away, because
WebExpress signs none without. With a shorter maximum (90 days where the setting is missing) such a
token ends after it (`IAccessTokenManager.MaximumLifetime`), and the dialog says so.

Every request that is no `GET` or `HEAD` is a write, and a write takes the scope of its area. The
endpoint names it with `[WriteScope(AccessTokenScope.…)]` (`WebAttribute/WriteScopeAttribute`, on the
sealed class: the framework does not read the attributes of its bases);
`AccessTokenManager.Accepts` refuses a token without that very scope, and the request is answered
like one without a sign-in (`401`). What the owner may do still applies on top.

|Scope             |Opens for writing
|------------------|------------------------------------------------------------------------------
|`write:tickets`   |Objects and what belongs to them: drafts, comments, attachments, tags, relations, shares, approvals, transitions, operations and moves, the boards, plans and sprints they are moved on (of an insight as well), appointments, polls, requests of the portal
|`write:workflows` |Workflows, their drafts and the statuses
|`write:forms`     |Forms, their drafts and their use in the portal
|`admin:tenant`    |Tenants

**An endpoint without the attribute refuses the writes of every token**, whatever its scopes. That is
the default for a new endpoint and holds on purpose for

- what no scope covers: workspaces, classes, fields, priorities, service levels, calendars, security
  levels, templates, relation types, grants, accounts, groups, organizations, insights and saved
  searches themselves, imports, automations, webhooks, mail, LDAP and the settings;
- what only arranges a view: columns, quickfilters, tabs, dashboards, hierarchy paths, favorites,
  appearance;
- what a token must never do: change the profile, a password, a second factor or a token, its own
  included.

`UnitTestAccessTokenWriteScope` (and `UnitTest…WriteScope` of portal, calendar and polls) pins the
endpoints each scope opens: one that is opened belongs into that list. Reads are not narrowed by the
scopes; a token reads what its owner may read.

An endpoint every request of which is a `POST`, such as the MCP server's, carries `[TokenScoped]`
(`WebAttribute/TokenScopedAttribute`) instead and judges the scopes itself, through
`IAccessTokenManager.GetCurrentToken`; no other endpoint may carry it. The scopes are the constants
of `AccessTokenScope`; for the MCP server `read:structure` covers reading workspaces, classes,
fields, service levels, accounts and grants.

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
  be marked privileged. The setting pages' REST endpoints are guarded by their authorization only,
  except the sign-in policy, which demands the page's `ManageSettingsAction` itself.
- **The second factor** is the method `totp` (`WebIdentity/TotpElevationVerifier`, `MultiFactor`)
  of accounts that have one: a code or a recovery code. The strongest method is offered, so these
  accounts confirm everything with a code, the settings included. KleeneStar's own actions are
  `CreateTokenAction`, `ManageSecondFactorAction` and `ResetSecondFactorAction`.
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

## Accounts from an identity provider (SCIM)

`KleeneStar.Scim` lets an identity provider create, change and disable the accounts of its source
and maintain groups of them. It signs nobody in: that stays with the source. See
`KleeneStar.Scim/docs/kleenestar.scim.md`.

## Who administers accounts

The permission model's chains start at a workspace; an account belongs to none. Until there is an
installation scope, the account administrators are the active members of the administrators
group (`Group.AdministratorsId`, the seeded `Admin`), checked by `AccountAuthorization`. It gates
reset links and every write of `/api/1/identities`, and fails closed.

## Audit

`PasswordChanged` (actor: the owner, or nobody for a link) and `PasswordResetIssued` (actor: the
administrator, or the system for the recovery link) are recorded; neither a password nor a secret
reaches the log. The second factor adds `SecondFactorActivated`, `SecondFactorRemoved`,
`RecoveryCodesIssued`, `RecoveryCodeUsed`, `SecondFactorRequested` (the password was right, the
code is missing) and the change of the `SignInPolicy`; a wrong code is a `SignInFailed`, and
`SignedIn` is recorded only once the credentials were issued.

## Known gaps

- A changed password does not revoke credentials already issued; they expire with their lifetime.
- No self-service "forgot password" (there is no mail delivery).
- The second factor is a code of an app; there are no passkeys and no security keys.
