# Changelog

Notable changes to this project are listed here. Versions follow [Semantic Versioning](https://semver.org/).

## [Unreleased]

## [1.1.1]

### Changed

- The update check uses the repository's new name, Network-Toggle, instead of relying on GitHub's redirect

### Fixed

- The connection in use can now be clicked. When Windows picked it on its own, clicking it locks it in, so IPv6 sites follow it too
- Choosing a connection now works even when its network adds an extra route metric. Other connections go on standby at metric 1000 instead of 50
- After switching away from USB tethering, IPv6 comes back on the other connections straight away instead of after the router's next announcement

## [1.1.0]

### Added

- Notification area icon with **Open**, **Check for updates** and **Exit** in its right-click menu
- Update check when the app starts, with a notification and an **Update** button when a new version is out

### Changed

- Closing the window keeps the app running in the notification area
- Opening the app while it's already running shows the existing window

### Fixed

- Switching to USB tethering, or any connection without IPv6, no longer leaves IPv6 sites such as Google and YouTube on the old connection
- The IPv6 priority is now saved too, so your choice is kept after a restart instead of only for IPv4

## [1.0.0]

### Added

- List of every active connection, including USB Ethernet and USB tethering
- Switching between connections with one click
- Connected Wi-Fi network name
- Live download, upload and link speed
- **Restore Windows default** button
- Glass-style window and app icon
