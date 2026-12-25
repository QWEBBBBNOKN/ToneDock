[Русский](README.md) · **English**

# ToneDock

**Windows x64 · Bluetooth Classic · Russian interface**

ToneDock remembers audio profiles and volume for each pair of Bluetooth headphones. You can keep stereo playback active when a game or call would otherwise switch your headphones to hands-free audio.

[**Download for Windows x64**](https://github.com/QWEBBBBNOKN/ToneDock/releases/latest) · [Release history](CHANGELOG.md)

![Bluetooth profiles and headphone volume](docs/device.png)

## Quick start

1. Under **Releases → Assets**, download and extract `ToneDock-<version>-win-x64.zip`. The app includes .NET and is unsigned.
2. Connect your Bluetooth headphones in Windows. Run `ToneDock.exe` and select your headphones in the top left corner. This selects the device to configure without changing the Windows audio output.
3. Switches take effect immediately. Click **Сохранить профили** to remember all current profile states. Enable automatic profile restoration for the device and globally in Settings.

**Turning off Голосовая связь (Hands-Free) disables the headset microphone.** Select another microphone for calls. Changing a profile can briefly interrupt playback.

## Device settings

ToneDock shows the Bluetooth Classic profiles detected or previously saved for each device. If a call or game lowers playback quality, keep **Стереозвук** (A2DP) on and turn off **Голосовая связь** (HFP). HSP is the older headset profile. AVRCP controls playback commands between Windows and your headphones. Some devices also expose incoming audio or call gateway profiles. **Службы** lists additional services for reference.

- **Запомнить громкость** restores the selected volume on connection. To save a new value, turn it off, adjust the volume and turn it on again.
- **Сбросить** clears the selected device’s rules, saved volume and theme. Re-enable any disabled services you want to restore before resetting.
- The default theme depends on the device address. Under «Настройки → Оформление → Изображение», automatic artwork uses the device name and falls back to over-ear headphones. Choose over-ear, on-ear, earbuds or waveform only for each device. Animation pauses while minimized or in the tray.
- When Windows reports battery data, the percentage appears in the window and tray. The low battery warning defaults to 20%. Choose a threshold from 10% to 30% in 5% steps. A second alert appears at 5%.
- Press **F5** to refresh devices and **Ctrl + Tab** to switch tabs. Left-click the tray icon to open ToneDock or right-click for commands.

## Volume and updates

The mixer controls individual sessions on the selected stereo output. Right-clicking an app on the taskbar shows its volume next to the Windows menu if ToneDock finds a matching audio session on the default output.

![Mixer with example sessions](docs/mixer.png)

Drag anywhere on a slider or click the speaker icon to mute. If an app is missing, start playback and press **F5**. A browser can have multiple audio sessions. Per-session volumes are not restored on reconnect. To disable the taskbar panel, turn off **Громкость по ПКМ на панели задач** in Settings.

Windows and the device driver determine which profiles and battery data are available. Screenshots use sample data. The headphone illustration is shared across models.

Close the app using **Выйти** in the tray before replacing its files. Preferences live in `%LOCALAPPDATA%\ToneDock\profiles.json`. Disable startup before uninstalling.

## Build

On Windows x64 with the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), run `.\build.bat` for a compact build requiring the .NET 8 Desktop Runtime, or `.\build.bat standalone` for a self-contained executable. Run `.\package.ps1` to test and create a ZIP and SHA-256 checksum in `artifacts`.

[Project files (Russian)](docs/files.md) · [Release guide (Russian)](docs/release.md)

## Licenses

ToneDock code is distributed under the [MIT License](LICENSE). The embedded fonts [Onest](licenses/Onest-OFL.txt) and [Unbounded](licenses/Unbounded-OFL.txt) are distributed under the SIL Open Font License 1.1.
