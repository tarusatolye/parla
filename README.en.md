# Parla

[🇹🇷 Türkçe](README.md) | 🇬🇧 **English**

[![Version](https://img.shields.io/badge/version-0.2.0-2c7be5?style=flat-square)](https://github.com/tarusatolye/parla/releases/tag/0.2.0)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%2F11-0f172a?style=flat-square)](#)
[![License](https://img.shields.io/badge/license-MIT-16a34a?style=flat-square)](LICENSE)

**Parla** is a lightweight native C# / WPF Windows 10/11 desktop utility to control **Brightness**, **Contrast**, **Color Temperature (Kelvin)**, and **Monitor Input Source (HDMI / DisplayPort / USB-C)** directly from the system tray.

## Screenshots

| Tarus Style | Windows Style |
|---|---|
| ![Parla Tarus Style](docs/screenshots/parla-flyout-en.png) | ![Parla Windows Style](docs/screenshots/parla-windows-en.png) |

![Parla Settings Window](docs/screenshots/parla-settings-en.png)

## Key Features

- **Hardware DDC/CI Control (`dxva2.dll`)**: Adjusts real hardware monitor brightness (VCP `0x10`) and switches monitor inputs (VCP `0x60`) on supported external displays.
- **Input Source (Device) Switcher**: Switch between devices connected to the same monitor (`HDMI 1`, `HDMI 2`, `DisplayPort 1`, `USB-C`) with one click or hotkeys, assign custom names (e.g. `PS5`, `Work PC`), and hide unused ports.
- **Internal Displays (WMI) & Software Fallback**: Controls laptop panels via Windows WMI and falls back smoothly to Gamma Ramp + dimming overlay on non-DDC displays.
- **Active Color Temperature (2,700 K – 9,300 K)**: Real-time warmth control from warm amber to neutral `6,500 K` and cool daylight.
- **Dual Flyout Styles (Tarus / Windows)**: Choose between the signature Tarus card layout or a native Windows-style flyout.
- **Modes, Schedules, App Rules & Triggers**: Time-based schedules, per-application display rules, and idle/lock/battery triggers.
- **Rich Global Hotkeys**:
  - Brightness, contrast, temperature steps & exact brightness percentage
  - `Cycle modes`, `Switch active display`
  - `Cycle input source`, `Switch to specific input` (bind separate keys to devices on the same monitor), and `Switch to previous input`
- **Portable Mode (`portable.flag`)**: When `portable.flag` exists next to `Parla.exe`, all settings are stored in a local `data` folder instead of `%APPDATA%`.
- **Bilingual & Themed**: 9 Tarus themes (including Windows System), custom accent colors, and instant **Turkish / English** switching.

## macOS

A native Swift menu bar port for macOS 13+ lives in `mac/` (DDC/CI on Apple Silicon, software colour temperature, modes, schedules, app rules, CLI).

```bash
./build-mac.sh
open dist-mac/Parla.app
dist-mac/Parla.app/Contents/MacOS/Parla --probe
```

## Build & Verify

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
.\dist\Parla.exe --probe
.\dist\Parla.exe --self-test
```

## User Agreement & License

- Terms & Disclaimer (TR): [KULLANIM-SOZLESMESI.md](KULLANIM-SOZLESMESI.md)
- Open-source license: [LICENSE](LICENSE)
