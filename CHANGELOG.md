# Changelog

## [v1.2.0](https://github.com/Cronesofdeath/ASUS-FanPilot-Dial/releases/tag/v1.2.0)

### Fixed

- **Follow G-Helper** continues to detect the performance mode when G-Helper runs as administrator.
- Dashboard warnings survive sensor refreshes. An unconfirmed firmware reset still requires explicit recovery.
- The dashboard, tray toggle and global shortcut can no longer interrupt calibration. **Restore firmware control** remains available.

### Changed

- FanPilot tries `settings.json.bak` when it cannot read the main settings file. The next save preserves the damaged file as `settings.json.damaged`.
- **Older copy** identifies a saved profile that differs from its library preset. Updating a preset leaves the running curve alone.
- FanPilot caches unchanged G-Helper settings and reuses the process handle when Windows allows it.
- Startup and bridge logs rotate at 512 KiB, with one previous file retained per log.

## v1.1.0

- Put both fan gauges first on a compact dashboard, with G-Helper mode and FanPilot cooling side by side.
- Remember the saved preset for each profile and hold the current editor tab during G-Helper mode changes.
- Save drafts without sending fan commands. Start, stop, and apply a saved running curve from the dashboard.
- Add hardware status in Settings and a link that jumps to RPM calibration when the scale is missing.
- Show the installed version and link to the latest GitHub release from Settings.
- Keep the Stop label tied to the active fan-control method and report a rejected profile switch without claiming it is running.

## v1.0.0 Experimental

First public experimental release of ASUS FanPilot Dial.

- Run a cooling curve or fixed PWM while G-Helper manages laptop performance modes.
- View individual fan RPMs, CPU temperature and NVIDIA GPU temperature when available.
- Edit paired fan curves with exact point entry, temperature preview, per-profile drafts and named presets.
- Open Advanced tuning for sensor sources, response delays, RPM calibration and draft reset.
- Use tray controls, a configurable global shortcut and optional start with Windows.
- Restore firmware control through the dashboard, curve workspace or tray. The app reports an unconfirmed reset and provides a retry action.
- Use the included offline demo with simulated fans to explore the interface.
