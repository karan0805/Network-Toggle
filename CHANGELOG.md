# Changelog

Notable changes to this project are listed here. Versions follow [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Changed

- The update check uses the repository's new name, Network-Toggle, instead of relying on GitHub's redirect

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
