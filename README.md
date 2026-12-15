# X14 Fan Control

Manual fan control and temperature monitor for the **Acer Swift X 14 (SFX14-71G)**.

On this laptop the fan is normally controlled only indirectly, through Acer's performance
profiles combined with the power limit (TDP). X14 Fan Control lets you set the fan yourself:
a fixed speed, a custom fan curve, or full speed. It also shows CPU, GPU and system
temperatures, fan speed and power draw.

> **Not affiliated with Acer.** "Acer" and "Swift" are trademarks of Acer Inc. and are used here
> only to name the hardware this tool is made for. Use at your own risk (see [License](#license)).

![Gaming layout](docs/screenshot-gaming.png)

<details>
<summary>Classic layout (bright and dark)</summary>

![Classic Bright](docs/screenshot-classic.png)

![Classic Dark](docs/screenshot-classic-dark.png)
</details>

<details>
<summary>Fantasy layout</summary>

![Fantasy layout](docs/screenshot-fantasy.jpg)
</details>

## Features

- **Fan modes:** Auto (the laptop decides), Maximum, Manual (fixed %), Fan curve.
- **Fan curve editor:** drag points with the mouse, or type the values in a table. 2–10 points.
  The curve can follow the hottest sensor, the CPU only or the GPU only.
- **Four curve profiles:** keep four different curves (e.g. quiet, balanced, cool) and switch
  between them with one click, in the window, the *Fan* menu or the tray menu.
- **Hysteresis:** the fan speeds up immediately, but only slows down once the temperature
  has dropped by a set amount. This stops it from constantly speeding up and down.
- **Emergency maximum:** above a set temperature (default 90 °C, at most 100 °C) the fan runs
  at full speed until the temperature is 8 °C lower again, and for at least 10 seconds.
  At 100 °C this always happens, whatever the settings say (in Manual and Fan curve mode;
  in Auto mode the laptop's own control is in charge).
- **Monitoring:** CPU, GPU and system temperature, fan rpm, CPU package power, GPU power and
  power limit, with a 5-minute history graph.
- **Five designs** under *Layout*: Classic Bright, Classic Dark, Gaming Blue, Gaming Red
  (animated gauges) and Fantasy (a forest look with a turning leaf fan).
  Animations can be switched off under *Settings*.
- **Menu bar** in all layouts (File, Fan, Layout, Settings, Help).
- **Tray icon** with the current CPU temperature, quick mode menu, close-to-tray.
- **Autostart** at logon without a UAC prompt (optional).
- No internet access, no telemetry, no driver installation.

**Languages:** English (default), Deutsch, Français, Español, Italiano, Русский, Türkçe, 中文.
Switch under *Settings → Language*; the window changes at once, no restart needed.
Corrections from native speakers are welcome (the texts are in [src/Lang.cs](src/Lang.cs)).

## Requirements

- Acer Swift X 14, model **SFX14-71G** (tested: i7-13700H, RTX 4050, BIOS V1.61, one fan).
- Windows 10 or 11. Uses .NET Framework 4, which is part of Windows.
- Administrator rights (the fan controller is only accessible to administrators).

**Other Acer models:** the app warns you at the first start and offers a *view-only* mode,
in which it reads the sensors but never touches the fan. Controlling the fan on an untested
model is possible but at your own risk: other models may have two fans or work differently.

## Installation

1. Download the latest `X14FanControl-vX.Y.Z.zip` from [Releases](../../releases).
2. Extract it to a folder of your choice and start `X14FanControl.exe`.
3. **Windows SmartScreen** will probably show *"Windows protected your PC"*, because the program
   is not code-signed (a certificate costs several hundred euros per year). Click
   **More info → Run anyway**. The source code is in this repository, so you can check it or
   [build it yourself](#building-from-source).
4. Confirm the **UAC prompt** (it shows "Unknown publisher" for the same reason).

If **Smart App Control** is turned on (Windows 11), unsigned programs are blocked completely
and there is no "Run anyway" button. In that case the app cannot be used without turning
Smart App Control off.

### Verifying the download

Each release lists the SHA-256 checksum of `X14FanControl.exe`. Compare it in PowerShell:

```powershell
Get-FileHash .\X14FanControl.exe -Algorithm SHA256
```

Releases built by GitHub Actions also carry a build attestation, which proves that the exe was
built from this repository's source code. With the [GitHub CLI](https://cli.github.com/):

```powershell
gh attestation verify .\X14FanControl.exe --repo ac-nabholz/x14-fan-control
```

## Usage

| Mode | What happens |
|---|---|
| **Automatic (Acer)** | The laptop controls the fan, as without this app. If the app never changed the fan, it does not touch it at all. |
| **Maximum** | Full fan speed. |
| **Manual** | Fixed speed in percent. Type a number and press Enter, use ↑/↓ (Shift = ±5), the slider or the preset buttons. |
| **Fan curve** | Fan speed follows the temperature according to your curve. |

- Closing the window keeps the app running in the notification area (can be turned off).
  Right-click the tray icon → *Exit* (or *File → Exit*) to quit.
- On exit the fan is handed back to the laptop's automatic control.
- Settings are saved in `%APPDATA%\X14FanControl\settings.ini`.

### Autostart

*Settings → Start with Windows* creates a scheduled task that starts the app at logon with administrator
rights and without a UAC prompt. For security, the task never starts the exe from your
download folder. Instead the app copies itself to `C:\Program Files\X14FanControl\`, which only
administrators can change, and the task starts that copy. When you start a newer version
later, it updates the copy automatically.

Turning autostart off removes the task and the copy.

## Safety notes

- The app keeps checking every 5 seconds that its fan setting is still active, and re-applies
  it if another tool (e.g. Acer's own software) changed it.
- If a sensor reports nonsense, or the emergency temperature is reached, the fan goes to full speed.
  At 100 °C this cannot be turned off and lasts at least 10 seconds.
- On a normal exit, a crash, logoff or shutdown, the fan is handed back to automatic control.
  **If the process is killed** (e.g. *End task* in Task Manager), the fan may stay at the
  last fixed speed until you start the app again or restart the laptop.
- The CPU and GPU protect themselves by throttling when they get too hot. A low fan setting
  cannot damage the hardware, but it can make the laptop slower and hotter.
- Very low fixed percentages have not been tested in detail.
- GPU power is only read while the GPU is active anyway, so that the app does not wake the
  GPU from its power-saving state.

## Uninstall

1. Turn off *Settings → Start with Windows* in the app (removes the task and the copy in Program Files).
2. Exit the app and delete its folder.
3. Optionally delete `%APPDATA%\X14FanControl`.

## Building from source

No Visual Studio or SDK needed; the C# compiler that ships with Windows is enough.

```powershell
.\build.ps1
```

This creates `X14FanControl.exe`. `.\build.ps1 -Dev` additionally includes test options such as
a demo mode with simulated values (`--demo`).

If you downloaded the source as a ZIP file, Windows marks the files as coming from the internet,
and PowerShell may refuse to run `build.ps1` ("running scripts is disabled on this system").
In the extracted folder, either unblock the files once:

```powershell
Get-ChildItem -Recurse | Unblock-File
```

or allow scripts for this one call only:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

A clone made with `git clone` is not affected.

A program you build yourself is not marked as downloaded, so SmartScreen does not warn about it.
The UAC prompt ("Unknown publisher") still appears, because the app needs administrator rights and
is not signed.

## How it works

The fan and sensors are accessed through the Acer WMI class `root\WMI:AcerGamingFunction`:

| Method | Input | Purpose |
|---|---|---|
| `GetGamingSysInfo` | `0x01 \| id << 8` | Sensors: 1 = CPU °C, 2 = fan rpm, 3 = system °C, 10 = GPU °C (0 while the GPU sleeps) |
| `SetGamingFanBehavior` | `0x1 \| mode << 16` | 1 = Auto, 2 = Max, 3 = Custom |
| `SetGamingFanSpeed` | `0x1 \| percent << 8` | Speed in Custom mode |
| `GetGamingFanBehavior` / `GetGamingFanSpeed` | `0x1` | Read back the current setting |

CPU power comes from the Windows *Energy Meter* performance counters (Intel RAPL), GPU power
from NVIDIA's NVML library, which is part of the graphics driver.

## Help support more models

`tools\probe.ps1` reads (never writes) the Acer WMI interface and the temperature sensors and
saves the result to `probe-result.txt`. If you own a different Acer laptop, run it as
administrator and attach the result to a GitHub issue.

## Security

Please report security problems privately via the repository's *Security* tab
(*Report a vulnerability*) instead of a public issue.

## License

[MIT](LICENSE). The software is provided "as is", without warranty of any kind.

The pictures of the Fantasy layout (`src/skin/`) were made with an AI image generator for this project.
