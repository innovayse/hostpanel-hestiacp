# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.4.0]

### Changed

- Built on Hostpanel.Sdk 3.19.0; `minHostVersion` is 0.12.0 and `plugin.json` names `sdkPackageVersion`.
- The entry class is now `HestiaCpProvisioningProvider` on `ProvisioningProviderBase` (was `HestiaCpProvisioningPlugin`); the manifest `entryPoint` follows.
- A panel whose API is switched off (HTTP error status with the code 11 or 21 in the body) is raised as a rejected server setting, so the connection test reports a failed authentication instead of an unreachable panel.
- Documented and verified against the HestiaCP source: `v-add-domain` adds the web, DNS and mail domain, the argument orders, return codes and listing members; the README section was rewritten.

### Added

- Product options: `ipAddress` (checked with `v-list-sys-ips`, refused as `AddressInvalid` or `AddressTaken`), `shell` (checked with `v-list-sys-shells`, set with `v-change-user-shell` on create and package change) and `letsEncrypt`.
- A Let's Encrypt certificate is queued with `v-schedule-letsencrypt-domain` after the domain is added; failure to queue it does not fail the create.
- Create rolls the new user back when the shell is refused, as it does for a domain.
- Tests for the call deadline: response headers that never arrive and a body that stops arriving each end the call as a
  timeout failure when the 60 second deadline passes on an injected clock, not as a success and not as a missing object.

## [1.3.0]

### Added

- Package listing: the plugin implements `IProvisioningPanelPackagesPlugin` and declares the `provisioningPanelPackages`
  capability. `v-list-user-packages` is read once and each package is reported with its disk and traffic quota and its
  limits of web domains, mail accounts and databases. A limit HestiaCP prints as unlimited is reported as no limit, and the
  inode quota is empty because HestiaCP has none. The change package operation checks the package against the same
  listing.
- More usage figures: the usage of an account now also carries the number of web domains, mail accounts and databases in
  use and their limits, read from the same `v-list-user` answer. The inode figures stay empty.
- Reseller refusal: a create for the reseller level is refused with the reason `Other` before any request, and a listing
  of the reseller level is an empty page, because HestiaCP has only users and administrators. A plain user is never made
  in place of a reseller.

### Not done

- Pending is not used: every HestiaCP command is answered when it has finished.
- Single sign on stays not supported: HestiaCP has no command that issues a sign in link.

## [1.2.0]

### Changed

- The plugin is built on Hostpanel.Sdk 3.11.0.
- The address of the panel is built by the SDK's `PanelServerAddress`, and `HestiaCpAddress` keeps only HestiaCP's default
  port 8083 and the paths of the API and the login page. It takes the server connection instead of its parts, and moves from
  the Domain to the Application layer, because the Domain must not reference the SDK. A host name that carries a path, a
  query, credentials, a percent sign or white space is refused as a wrong server setting before any request.
- `minHostVersion` is now 0.9.0, the first host release that ships Hostpanel.Sdk 3.11.0 (host 0.8.0 ships 3.10.0, and a host refuses a plugin built on a newer SDK than its own). The plugin calls `PanelServerAddress`, which is new in 3.11.0, and an older host does not have it, so the call would fail there with a missing type error.

## [1.1.0]

### Added

- Login details: the plugin implements `IProvisioningPanelLoginPlugin` and lists the `provisioningPanelLogin` capability. The
  client sees the user name, the first domain of the account, the server's address and the address of the panel's login page,
  and no password, because HestiaCP never reveals one.
- The access key is checked for its shape in the Domain (`HestiaCpAccessKey`): one colon, a key id of 20 and a secret of 40
  characters, the shape HestiaCP reads as an access key. A key of another shape is raised as a rejected key without a
  request, and the README says which commands the key must be allowed.

### Changed

- `minHostVersion` is 0.7.0 (it was 0.4.0). The plugin declares the `provisioningPanelLogin` capability (SDK 3.9.0), and
  0.7.0 is the first host release that reads it. An older host would refuse the manifest.
- Built on `Hostpanel.Sdk` 3.10.0.
- A failed list command is read as HestiaCP answers it today: HTTP 400, or 422 for an invalid object, with a text body. The
  client asks for the return code again, so an unknown user is answered as not found instead of being raised as a foreign
  server. An answer of HTTP 200 with text, which an older panel gives, takes the same path.
- Return code 22 is gone. The HestiaCP source defines no such code; 21 is the disabled API. A 22 is now an unrecognised code and
  is raised.
- The README separates what was read from the HestiaCP source (the failure answers, the return codes, the argument order of
  `v-add-user`, the members of the listings, the key shape) from what still needs a live server, and says that
  `v-add-domain` adds the web domain, and the DNS zone and mail domain where the server has them.
- The doc comment of the account listing says it is always one page and why, so no cursor is added later.
- Tests pin that a create refused over its domain leaves no user and that the next attempt creates the account.

## [1.0.1]

### Changed

- Built on `Hostpanel.Sdk` 3.7.0.
- The panel client is taken with `IPanelTransport.CreateClient(PanelServerConnection)`, so the operator's setting "accept a self signed certificate" works for a HestiaCP server.
- Every call now goes through `PluginHttp`: it has a deadline, the answer is read with a 16 MiB bound, the final address is checked, and a refused or dropped connection, a timeout or an oversized answer arrives as the plugin's own `HestiaCpProtocolException` with no address in its message.
- Tests: the SDK checks `PluginHttpContract.AssertRedirectIsNotFollowedAsync` and `PanelTransportContract` (self signed refused by default, accepted for the allowed server only) were added.

## [1.0.0]

### Added

- First release: a Hostpanel provisioning plugin for the HestiaCP control panel, built on `Hostpanel.Sdk` 3.5.0.
- Creates a hosting account (a HestiaCP user with its web domain), suspends, re-activates and deletes it, moves it to another package, sets its password, reads its disk and traffic usage, lists the accounts of a server and tests the connection to it.
- Every operation is safe to repeat after a lost answer, as the SDK contract requires.
- Single sign on is reported as not supported, because HestiaCP has no command that issues a sign-in link.
- The plugin icon, the cover and the screenshots show the official HestiaCP mark, unaltered, with only a role and title added to the icon.
