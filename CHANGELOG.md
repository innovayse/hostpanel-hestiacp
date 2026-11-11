# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.0.0]

### Added

- First release: a Hostpanel provisioning plugin for the HestiaCP control panel, built on `Hostpanel.Sdk` 3.5.0.
- Creates a hosting account (a HestiaCP user with its web domain), suspends, re-activates and deletes it, moves it to another package, sets its password, reads its disk and traffic usage, lists the accounts of a server and tests the connection to it.
- Every operation is safe to repeat after a lost answer, as the SDK contract requires.
- Single sign on is reported as not supported, because HestiaCP has no command that issues a sign-in link.
- The plugin icon, the cover and the screenshots show the official HestiaCP mark, unaltered, with only a role and title added to the icon.
