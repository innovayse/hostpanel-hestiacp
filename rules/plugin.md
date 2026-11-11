# The plugin

> **Required:** every member documented, every block braced, every change tested.
> [documentation.md](documentation.md) · [code-style.md](code-style.md) · [testing.md](testing.md)

This repository holds one Hostpanel provisioning plugin, published by Innovayse. The plugin contract
is the `Hostpanel.Sdk` NuGet package, pinned to one released version in
`Directory.Packages.props`. Move the pin deliberately, with a `CHANGELOG.md` entry.

## Layout

```
src/Innovayse.Hostpanel.Plugins.<Name>/
  plugin.json                  the manifest the host reads
  Domain/                      pure rules and value types: return codes, units, addresses, account values
    Enums/                     the enums, with explicit values where they are stored or sent
    Exceptions/                typed failures of Domain rules, such as a server setting that cannot name a panel
  Application/                 the entry point (<Name>ProvisioningPlugin) and the behaviour it orchestrates
    Interfaces/                ports: the calls the plugin makes to the vendor, as I<Name>Api
  Infrastructure/              everything that touches the outside world
    Configuration/             setting keys and client options
    Dtos/                      the vendor's JSON shapes, mapped to Domain types before they leave
    Exceptions/                typed vendor failures
tests/Innovayse.Hostpanel.Plugins.<Name>.Tests/   mirrors src/, plus Architecture/ and Support/
```

Dependencies point inward only: Infrastructure may use Application and Domain, Application may
use Domain, Domain uses nothing of ours. The entry point is the one Application class allowed
to build the Infrastructure client, because the host creates the plugin and the plugin has to
compose itself. `Architecture/LayerDependencyTests` enforces this.

## The manifest (`plugin.json`)

- `id` is the plugin id: lower case, digits and single hyphens, never changed after release.
- `author` is `Innovayse`. `type` is `Provisioning`. `sdkVersion` matches the SDK the plugin builds against.
- `entryPoint` is the full name of the plugin class,
  `Innovayse.Hostpanel.Plugins.<Name>.Application.<Name>ProvisioningPlugin`, and must be updated if the class moves.
- `settings` declares every setting the code reads. A secret setting has `"type": "secret"`; the host
  stores it encrypted and never shows it again. `PluginManifestTests` fails when the code reads a
  key the manifest does not declare.
- `version` equals `<Version>` in the project file and the release tag, without the `v`.

## What a plugin may and may not do

- **Never carry the host's assemblies.** The SDK is referenced with
  `ExcludeAssets="runtime"`: the host already loads them, and a second copy breaks every cast.
  The host also refuses a package holding an assembly it reserves. The package holds exactly
  the plugin assembly, `plugin.json`, `CHANGELOG.md`, `assets/icon.svg` (the icon the manifest names) before signing.
- **Reach the panel only through `IPanelTransport`.** Never create an `HttpClient` or a handler: the host's address guard, private routes, timeouts and no retry rule apply to the transport alone. The server and its credentials arrive in each call; the plugin keeps no per-server state.
- **Never log or report a credential, a token or a vendor response body.**
- **A panel answer is an outcome, not an exception**: a refusal, a missing account and an operation the panel lacks are results; throw only when the outcome is unknown. Never return the panel's text, a user name or a secret in a result.
- **No external product names, internal system names or real client data** in code, comments,
  fixtures or documentation.

## Signing and release

An uploaded package carries a detached Ed25519 signature, `plugin.sig`, at its root. The host
verifies it at install and before load against the public keys its operator trusts. The
private key never enters this repository, a pull request or a developer machine.

1. Bump `<Version>` in the project file, `version` in `plugin.json`, and add a `CHANGELOG.md` section headed `## [X.Y.Z]` with at least 10 characters of notes: the file ships inside the package, the marketplace shows that section as the release notes, and the release stops without it.
2. Merge to `main`; `ci.yml` must be green (build with warnings as errors, tests, package check).
3. Push the tag `vX.Y.Z`. `release.yml` verifies the tag equals the project and manifest versions,
   builds and tests, then stops at the protected `release` environment, which needs a reviewer.
4. After approval the job stages the two files, builds the signer from a pinned commit of the
   public Hostpanel repository (`HOSTPANEL_SIGNER_REF`), signs the folder with the environment
   secrets `PLUGIN_SIGNING_KEY` (the base64 of the 32-byte private key) and
   `PLUGIN_SIGNING_KEY_ID`, zips `plugin.json`, the assembly and `plugin.sig`, and attaches the
   zip and its SHA-256 to a GitHub release.
   The `publish` job then uploads that same zip, downloaded from the release, to the plugin
   marketplace with `HOSTPANEL_PLUGINS_API_KEY`; a re-run reuses the release and never signs twice.
5. Operators add the public key under the host's `PluginSigning:OperatorKeys` (key id and the
   base64 of the 32-byte public key), then upload the zip on the Plugins page.

The signer is pinned to a commit, never a branch, so the tool that touches the key cannot change
under a release. The signing format is the host's own; a plugin repository never reimplements it.
Removing a trusted key is the only revocation today, and an older signed version stays
installable for as long as its key is trusted.
