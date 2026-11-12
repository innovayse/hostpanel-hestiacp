# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.0.1]

### Changed

- Built on `Hostpanel.Sdk` 3.7.0 and requires a host of 3.7.0 or later (`minHostVersion`).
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
