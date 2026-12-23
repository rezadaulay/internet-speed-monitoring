# Changelog

Changes are recorded here using Keep a Changelog sections.

## [Unreleased]

## [0.4.0] - 2026-12-23

### Added

- Filter history by the last 1, 6, or 12 hours, 1, 2, or 7 days, or 1 month.
- Refresh the history view manually or let it update every minute.
- Export the selected time range to CSV.
- Add the MIT license.

### Changed

- Retain history for up to one month using daily files for new records.

## [0.3.0] - 2026-12-23

### Changed

- Allow custom connection and speed test intervals in seconds, with a 5-second minimum.
- Convert saved minute-based speed intervals when loading older settings.
- Add author credit to the README.

## [0.2.0] - 2026-12-23

### Added

- Windows tray monitoring with configurable connection checks and download tests.
- Windows alerts, local history, CSV export, and an offline Help page.
- xUnit tests and GitHub Actions checks.
- Signal Bars app icon and color-coded system tray icons.
