# Hostpanel HestiaCP plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/)

A provisioning plugin for [Hostpanel](https://github.com/innovayse/hostpanel) that runs hosting accounts on
[HestiaCP](https://hestiacp.com) servers, published by Innovayse. It is an external plugin: a separate .NET class library
that references only the published `Hostpanel.Sdk` package and implements its `IProvisioningPanelPlugin` contract.

- Plugin id: `hestiacp`, server module `hestiacp`, type `Provisioning`, manifest version 2, capability `provisioningPanel`.
- SDK: `Hostpanel.Sdk` **3.7.0** from nuget.org, pinned in `Directory.Packages.props`.
- Target: `net8.0`.
- Owner and publisher: Innovayse. License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

## What it does

A hosting account is a HestiaCP user with one web domain. The user name the host chooses is the account reference.

| Host operation | HestiaCP command | Notes |
|---|---|---|
| Create | `v-add-user`, `v-add-domain` | The domain, user name, password and the other inputs are checked first, with no request for a bad one (`DomainInvalid` and so on). The package is not read first: the panel answers an unknown package itself (`PackageUnknown`), so a retry still works after the package left the list. A user that already exists is answered `AlreadyApplied` with its domain; one that exists without a domain (an earlier attempt stopped half way) gets the domain added. The host chooses the user name and repeats it on every attempt, so an existing user with that name is taken to be the account. When the domain is refused, the user this call created is deleted again. |
| Suspend | `v-suspend-user` | Return code 5 (already suspended) is a success. |
| Unsuspend | `v-unsuspend-user` | Return code 6 (already active) is a success. |
| Terminate | `v-delete-user` | A missing user is `AlreadyApplied`. A refusal over a user that still exists is a refusal. |
| Change package | `v-list-user`, `v-list-user-packages`, `v-change-user-package` | An account already on the package writes nothing. An unknown package is refused as `PackageUnknown`. |
| Change password | `v-change-user-password` | A password the panel rejects is refused as `PasswordRejected`. |
| Usage | `v-list-user` | Disk and traffic used and their quotas, converted from megabytes to bytes. An unlimited quota is reported as no limit. |
| Test connection | `v-list-users`, `v-list-sys-config` | Reports the version and the number of hosting accounts (administrators are not counted). |
| List accounts | `v-list-users` | One page with every hosting account; administrators are left out. |
| Single sign on | none | Answered `NotSupported`. HestiaCP has no API command that issues a sign-in link. |

Return codes of HestiaCP are the `HestiaCpReturnCode` enum and keep their numbers. They are turned into the host's
`PanelRefusalReason` in one place (`Application/HestiaCpRefusals.cs`), but only the codes that describe the command itself
(invalid input, missing or existing object, a limit, a key without the permission). A busy or broken panel, an object in use, a
disabled subsystem, a code nobody documents, a disabled API and a rejected or missing key are thrown, so the host retries
or the operator fixes the server setting; the connection test reports a rejected key as a failed authentication. The panel text is never returned, logged or put in
an exception message, and no password or access key is ever logged.

## Server setup

1. In HestiaCP create an API access key for an administrator (Server settings, Configure, Security, API, Access keys) with
   the permissions to add and change users and domains and to list them.
2. Allow the Hostpanel server's address in the panel's API allowed IP list, and make sure the API is enabled.
3. In Hostpanel add a server with the module `hestiacp`, the panel host name, the API port (empty means 8083) and the access
   key, in the form `ACCESS_KEY_ID:SECRET_KEY`, as the access hash.

## Assumptions to verify in a sandbox

The plugin is tested against a fake panel that follows HestiaCP's documented API. These points come from the documentation
and from reading the panel, and have not been run against a real server yet:

- A list command that fails (for example `v-list-user` for an unknown user) answers HTTP 2xx with text, not JSON, and not an
  HTTP 4xx (a 4xx or 5xx is treated as a foreign or broken server and raised). The client then asks the
  same command again with `returncode=yes` to learn the code.
- Return codes 21 (API disabled) and 22 (API access denied) are treated as documented; a wrong key is an HTTP 401 or 403.
- `v-add-user` answers a user that already exists (code 4) before it checks the package; the retry of a create relies on it.
- `v-list-sys-config` carries a `VERSION` member, `v-list-users` and `v-list-user` carry `ROLE` (`admin` for an
  administrator), `SUSPENDED`, `PACKAGE`, `U_DISK`, `DISK_QUOTA`, `U_BANDWIDTH` and `BANDWIDTH`, all printed as text, sizes in
  megabytes.
- `v-add-user` takes the name of the client as its fifth argument, and `v-add-domain` picks the user's default address when
  none is given.
- A client without an e-mail address cannot get an account: HestiaCP requires a contact address, and the plugin refuses
  instead of inventing one.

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
  Application/       HestiaCpProvisioningPlugin (the entry point), refusal and account mapping, Interfaces/IHestiaCpApi (the port)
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
