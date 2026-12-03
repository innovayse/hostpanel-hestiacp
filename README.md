# Hostpanel HestiaCP plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/)

A provisioning plugin for [Hostpanel](https://github.com/innovayse/hostpanel) that runs hosting accounts on
[HestiaCP](https://hestiacp.com) servers, published by Innovayse. It is an external plugin: a separate .NET class library
that references only the published `Hostpanel.Sdk` package and implements its `IProvisioningPanelPlugin` contract.

- Plugin id: `hestiacp`, server module `hestiacp`, type `Provisioning`, manifest version 2, capabilities `provisioningPanel`,
  `provisioningPanelLogin` and `provisioningPanelPackages`.
- SDK: `Hostpanel.Sdk` **3.19.0** from nuget.org, pinned in `Directory.Packages.props`.
- Host: Hostpanel 0.12.0 or later, the first release that ships SDK 3.19.0 and so fills the product options (`PanelCreateAccountContext.ProductOptions`) the plugin reads. The manifest names the SDK in `sdkPackageVersion`.
- Entry class: `HestiaCpProvisioningProvider`, built on the SDK's `ProvisioningProviderBase` like the other provisioning plugins.
- Target: `net8.0`.
- Owner and publisher: Innovayse. License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

## What it does

A hosting account is a HestiaCP user with one domain. The user name the host chooses is the account reference.

| Host operation | HestiaCP command | Notes |
|---|---|---|
| Create | `v-list-sys-ips` and `v-list-sys-shells` (only when the product names an address or a shell), `v-add-user`, `v-add-domain`, `v-change-user-shell` (only with a shell), `v-schedule-letsencrypt-domain` | A reseller account is refused (`Other`) before any request, because HestiaCP has only users and administrators and a plain user would give the client less than was sold. `v-add-domain` adds three things under the one name, each only when the server runs that service and the package has room for it: the web domain (`v-add-web-domain`), the DNS zone (`v-add-dns-domain`) and the mail domain (`v-add-mail-domain`); it fails only when it could add none. The plugin therefore sends no separate DNS or mail command. The domain is then queued for a Let's Encrypt certificate with `v-schedule-letsencrypt-domain` (the panel issues it later from its own queue, so a domain whose DNS does not point at the server yet does not burn the certificate authority's failed validation limit); a certificate that cannot be queued is logged and does not fail the create. The domain, user name, password and the other inputs are checked first, with no request for a bad one (`DomainInvalid` and so on). The package is not read first: the panel answers an unknown package itself (`PackageUnknown`), so a retry still works after the package left the list. A user that already exists is answered `AlreadyApplied` with its domain; one that exists without a domain (an earlier attempt stopped half way) gets the domain added. The host chooses the user name and repeats it on every attempt, so an existing user with that name is taken to be the account. When the domain (or the shell) is refused, the user this call created is deleted again; if that deletion cannot be confirmed the call throws and the retry completes the existing user. |
| Suspend | `v-suspend-user` | Return code 5 (already suspended) is a success. |
| Unsuspend | `v-unsuspend-user` | Return code 6 (already active) is a success. |
| Terminate | `v-delete-user` | A missing user is `AlreadyApplied`. A refusal over a user that still exists is a refusal. |
| Change package | `v-list-user`, `v-list-user-packages`, `v-change-user-package`, `v-change-user-shell` | An account already on the package (and the product's shell) writes nothing. An unknown package is refused as `PackageUnknown`. |
| Change password | `v-change-user-password` | A password the panel rejects is refused as `PasswordRejected`. |
| Usage | `v-list-user` | Disk and traffic used and their quotas, converted from megabytes to bytes, and the number of web domains, mail accounts and databases with their limits. An unlimited quota is reported as no limit. HestiaCP counts no inodes, so those figures are empty. |
| List packages | `v-list-user-packages` | Every package with its disk and traffic quota and its limits of web domains, mail accounts and databases. A limit the panel prints as unlimited is reported as no limit. |
| Test connection | `v-list-users`, `v-list-sys-config` | Reports the version and the number of hosting accounts (administrators are not counted). |
| List accounts | `v-list-users` | One page with every hosting account and never a cursor, because the command takes no key to start after; administrators are left out. HestiaCP has no reseller role, so a listing of the reseller level returns an empty page; the panel was not run to confirm it. |
| Login details | `v-list-web-domains` | The user name, the first domain of the account, the server's address and the address of the panel's login page, with no password: HestiaCP never reveals one. An unknown user is `NotFound`. |
| Single sign on | none | Answered `NotSupported`. HestiaCP has no API command that issues a sign-in link. |

Return codes of HestiaCP are the `HestiaCpReturnCode` enum and keep their numbers. They are turned into the host's
`PanelRefusalReason` in one place (`Application/HestiaCpRefusals.cs`), but only the codes that describe the command itself
(invalid input, missing or existing object, a limit, a key without the permission). A busy or broken panel, an object in use, a
disabled subsystem, a code nobody documents, a disabled API and a rejected or missing key are thrown, so the host retries
or the operator fixes the server setting; the connection test reports a rejected key as a failed authentication. The panel text is never returned, logged or put in
an exception message, and no password or access key is ever logged.

Every call has a 60 second deadline, from the request to the last byte of the answer. A panel that never sends its response
headers, or whose answer stops arriving, ends the call as a timeout failure (`HestiaCpProtocolException`, naming the
command and the fault `TimedOut`, never the address): the outcome is unknown, so it is thrown for the host to retry, never
read as success or as a missing object. A caller's own cancellation is still a cancellation. The tests cover both cases on an
injected clock, so no real time passes.

## Product options

The host sends the choices stored with a product in `ProductOptions`. Keys the plugin does not know are ignored; a malformed value is refused (never repaired) before any write.

| Key | Meaning | Default |
|---|---|---|
| `ipAddress` | IPv4 address of the server the first domain is hosted on. It must be listed by `v-list-sys-ips` (by address or NAT address) and not be a dedicated address of another user: otherwise the create is refused as `AddressInvalid` or `AddressTaken`. | the user's default address |
| `shell` | Base name of the system shell (`bash`, `nologin`, ...), checked against `v-list-sys-shells`. It is set on create and on a package change when it differs from the user's shell (`SHELL` of `v-list-user`). | the package's shell |
| `letsEncrypt` | `yes` or `no`: queue a Let's Encrypt certificate for the first domain. | `yes` |

## Not offered, and why

- Status page (`IPluginStatus`): it is asked without a server, and a panel can only be reached with one. The connection test of each server shows the state.
- Extra web domains, mail accounts and databases, backups (`v-backup-user`, `v-list-user-backups`, `v-restore-user`), contact update and quick install apps need a way for a provisioning plugin to offer extra account actions, which the SDK does not have yet (an app plugin has routes, a provisioning plugin has none). The package limits already say how many domains, mailboxes and databases an account may hold.

## Server setup

1. In HestiaCP create an API access key for an administrator (Server settings, Configure, Security, API, Access keys). The
   key must be allowed these commands: `v-add-user`, `v-add-domain`, `v-suspend-user`, `v-unsuspend-user`,
   `v-delete-user`, `v-change-user-package`, `v-change-user-password`, `v-list-user`, `v-list-users`,
   `v-list-web-domains`, `v-list-user-packages`, `v-list-sys-config`, `v-list-sys-ips`, `v-list-sys-shells`, `v-change-user-shell` and `v-schedule-letsencrypt-domain`. A key of an ordinary user cannot create users.
2. Allow the Hostpanel server's address in the panel's API allowed IP list, and make sure the API is enabled.
3. In Hostpanel add a server with the module `hestiacp`, the panel host name, the API port (empty means 8083) and the access
   key, in the form `ACCESS_KEY_ID:SECRET_KEY` (the key id is 20 characters and the secret 40, as HestiaCP issues them), as
   the access hash. A value of another shape is refused without a request (`HestiaCpAccessKey` in Domain, raised as the typed
   `HestiaCpAccessRejectedException`), and the connection test reports it as a failed authentication.

## What was checked against the panel's source

Checked against the HestiaCP source (main branch, `bin/`, `func/`, `web/api/index.php`, `web/inc/helpers.php`); it was not run on a live server.

The plugin is tested against a fake panel. These points were read from the HestiaCP source (the `web/api/index.php`,
`web/inc/helpers.php`, `func/main.sh` and `bin/v-*` files of github.com/hestiacp/hestiacp, main branch) and not run on a
server:

- A list command that fails is answered with HTTP 400 (422 for an invalid object, 401 for the codes below) and a text body
  with no return code. With `returncode=yes` a command that ran and failed is answered HTTP 200 with its code. The client
  therefore asks a failed list command again with `returncode=yes` to learn the code, and reads HTTP 400 and 422 on a list
  command as such a failure; an older panel that answers HTTP 200 with the text takes the same path. Any other error
  status is not the API and is raised.
- Return codes 1 to 20 are the shell codes (`main.sh`). 21 is `E_API_DISABLED` in the web code (the shell uses 21 for a failed backup,
  which the plugin never runs). The panel defines no code 22, so there is none in the plugin: a 22 would be an unrecognised
  code and be raised. A wrong key, a refused address and a key that may not run the command are answered HTTP 401, which the
  plugin raises as a rejected key. A panel whose API is switched off answers HTTP 400 with the body `11` (HTTP 401 with `21`
  for an ordinary user's key); with the return code asked for, the plugin reads that body and raises it as a rejected setting
  too. The same `11` with HTTP 200 is a command's own "subsystem disabled" and is raised as a failure.
- A key is read as an access key only when the `hash` holds exactly one colon and its parts are 20 and 40 characters long.
  Any other value is read as the older single hash, which cannot contain a colon, so the panel answers that the
  authentication failed. The plugin checks this shape (`HestiaCpAccessKey`) and raises a rejected key without a request.
- `v-add-user` takes `USER PASSWORD EMAIL [PACKAGE] [NAME] [LASTNAME]` (the order the plugin sends), and it tests that the user
  exists (code 4) before it tests the package (code 3), so the retry of a create relies on something the source guarantees.
  The package defaults to `default`.
- `v-add-domain USER DOMAIN [IP] [RESTART]` adds the web domain, the DNS zone and the mail domain of the same name, each when
  `WEB_SYSTEM`, `DNS_SYSTEM` or `MAIL_SYSTEM` is set and the package still has room, and answers code 8 only when none could
  be added. What a client gets therefore depends on the server and the package. The IP address is the user's default when none
  is given; `v-add-web-domain` refuses an unknown address (code 3) and a dedicated address of another user (code 10).
- `v-schedule-letsencrypt-domain USER DOMAIN [ALIASES]` appends `v-add-letsencrypt-domain` to the panel's queue and needs the
  SSL support to be enabled (code 11 otherwise). `v-add-letsencrypt-domain` itself validates at once and so fails for a
  domain that does not resolve to the server yet.
- `v-change-user-shell USER SHELL` takes the base name of a shell from `/etc/shells`; `v-list-sys-shells json` prints them as a
  JSON array, and `v-list-sys-ips json` prints each address with `OWNER`, `STATUS` (`shared` or `dedicated`) and `NAT`.
- `v-list-users` and `v-list-user` print `NAME`, `PACKAGE`, `SHELL`, `ROLE`, `SUSPENDED`, `DISK_QUOTA`, `BANDWIDTH`, `U_DISK` and
  `U_BANDWIDTH`, with the counts `U_WEB_DOMAINS`, `WEB_DOMAINS`, `U_MAIL_ACCOUNTS`, `MAIL_ACCOUNTS`, `U_DATABASES` and
  `DATABASES`. `v-list-user-packages` prints `DISK_QUOTA`, `BANDWIDTH`, `WEB_DOMAINS`, `MAIL_ACCOUNTS` and `DATABASES` for each
  package, and `v-list-sys-config` prints `VERSION` under `config`.
- `v-list-users` takes no offset or key to start after, so the account listing is one page and has no cursor (the doc comment of `ListAccountsAsync` says so, so nobody adds one).

## Still to check on a real server

- The sizes `U_DISK`, `DISK_QUOTA`, `U_BANDWIDTH` and `BANDWIDTH` are megabytes, as the plugin reads them.
- A client without an e-mail address cannot get an account: HestiaCP requires a contact address, and the plugin refuses
  instead of inventing one.
- A create that is refused after the user was made removes the user again (`v-delete-user`), so the next attempt starts
  clean; if that removal itself fails the call throws, and the retry then finds the user, takes it for its own and adds the
  missing domain. Traced in `CreateAccountAsync` and tested against the fake panel (`HestiaCpCreateAccountTests`).

## Install

1. Download the signed ZIP from the releases of this repository and check it against the `.sha256` file.
2. Add the public key of the release to the host: `PluginSigning__OperatorKeys__0__KeyId` and
   `PluginSigning__OperatorKeys__0__PublicKey`. A package signed with an unknown key is refused.
3. In Hostpanel open Settings, Plugin Manager, Install Plugin and upload the ZIP.

## Development

```bash
dotnet restore Innovayse.Hostpanel.Plugins.HestiaCp.sln
dotnet build Innovayse.Hostpanel.Plugins.HestiaCp.sln -c Release
dotnet test Innovayse.Hostpanel.Plugins.HestiaCp.sln -c Release
```

The tests run against a fake panel (an HTTP handler that keeps users, domains and packages in memory), so they need no
network and no credentials. They run the SDK's own `ProvisioningContract` checks for idempotency, unknown accounts, the
connection test, listing and secrets, plus the refusals, the half finished create, the layer rules and the manifest.

Layout:

```
src/Innovayse.Hostpanel.Plugins.HestiaCp/
  Domain/            return codes, address, user and size values
  Application/       HestiaCpProvisioningProvider (the entry point), refusal and account mapping, Interfaces/IHestiaCpApi (the port)
  Infrastructure/    HestiaCpApiClient (one form POST per command), command names, Dtos/ (HestiaCP JSON), Exceptions/
  plugin.json        the manifest shipped in the package
  assets/icon.svg    the plugin icon named by "icon" in plugin.json
screenshots/       the cover and screenshots the marketplace shows (WebP, at most 2 MiB each), shipped in the package
design/            the editable SVG source of each image (not packaged)
tests/Innovayse.Hostpanel.Plugins.HestiaCp.Tests/   mirrors src/, plus Architecture/ and Support/
rules/                                              the house rules for this repository (start with rules/README.md)
.github/workflows/                                  ci.yml, release.yml
```

See `CONTRIBUTING.md` and `rules/`. In short: XML documentation on every type and member including private ones and tests,
braces on every block, one type per file, closed value sets are enums, and a secret is never logged or put in an exception
message.

## Brand assets

The HestiaCP logo belongs to its owner, the HestiaCP project. It is used here only to identify the panel this plugin
integrates with, unaltered in shape and colour, and does not mean the project endorses the plugin. The mark in
`src/Innovayse.Hostpanel.Plugins.HestiaCp/assets/icon.svg` and in the images under `design/` and `screenshots/` is
`web/images/logo.svg` from <https://github.com/hestiacp/hestiacp>.

## Signing and release

The package is signed with an Ed25519 key that belongs to Innovayse. The private key exists only as a secret of the
protected `release` environment of this repository; it is never in the repository, in a log or on a branch workflow.
Releases follow [rules/plugin.md](rules/plugin.md): raise the version in the project file and `plugin.json`, add a
`CHANGELOG.md` section, merge to `main`, then push the tag `vX.Y.Z`.
