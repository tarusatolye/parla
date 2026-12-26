<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/readme/afis-koyu.svg">
  <source media="(prefers-color-scheme: light)" srcset="docs/readme/afis-acik.svg">
  <img alt="Parla — Windows" src="docs/readme/afis-koyu.svg" width="100%">
</picture>

<p align="center">
  <a href="LICENSE"><img alt="Lisans: MIT" src="https://img.shields.io/badge/lisans-MIT-c8b89a?style=flat-square&labelColor=0c0b0a"></a>
  <img alt="Platform: Windows" src="https://img.shields.io/badge/platform-Windows-c8b89a?style=flat-square&labelColor=0c0b0a">
  <a href="https://github.com/tarusatolye/parla/releases/latest"><img alt="Son sürüm" src="https://img.shields.io/github/v/release/tarusatolye/parla?style=flat-square&color=c8b89a&labelColor=0c0b0a&label=s%C3%BCr%C3%BCm"></a>
</p>

<p align="center"><a href="README.md">Türkçe</a> · <b>English</b></p>

**Parla** is a lightweight native C# / WPF Windows 10/11 desktop utility to control **Brightness**, **Contrast**, **Color Temperature (Kelvin)**, and **Monitor Input Source (HDMI / DisplayPort / USB-C)** directly from the system tray.

### ◢ Screenshots

| Tarus Style | Windows Style |
|---|---|
| ![Parla Tarus Style](docs/screenshots/parla-flyout-en.png) | ![Parla Windows Style](docs/screenshots/parla-windows-en.png) |

![Parla Settings Window](docs/screenshots/parla-settings-en.png)

### ◢ What it does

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
- **Local connection**: while the app is open, other programs on the same computer can also read and change the brightness: [details (Turkish)](docs/yerel-baglanti.md).

### ◢ Install

[**Download the latest release →**](https://github.com/tarusatolye/parla/releases/latest)

- **Windows 10/11:** download `Parla.exe` and run it. If SmartScreen warns about an unsigned build, choose *More info → Run anyway*.

### ◢ Build from source

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
.\dist\Parla.exe --probe
.\dist\Parla.exe --self-test
```

### ◢ License

- Terms & Disclaimer (TR): [KULLANIM-SOZLESMESI.md](KULLANIM-SOZLESMESI.md)
- Open-source license: [LICENSE](LICENSE)

<p align="center"><sub><a href="https://tarus.tr">tarus.tr</a> · <a href="mailto:bilgi@tarus.tr">bilgi@tarus.tr</a> · PAFTA 11 · IŞIK · ÇARŞAMBA, SAMSUN</sub></p>
