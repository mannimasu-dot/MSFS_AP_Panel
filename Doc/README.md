# MSFS_AP_Panel

A small Windows autopilot panel for **Microsoft Flight Simulator 2024**. It connects to the simulator through SimConnect and lets you view and set the autopilot's altitude, vertical speed, heading and NAV1 frequency, and toggle the autopilot modes (AP master, ALT, HDG, APPR), from a compact window beside the sim.

## Features

- Live display of altitude, heading and airspeed (tape instruments) and the vertical-speed bar
- Set the target altitude (ALT), vertical speed (VS), heading (HDG) and NAV1 frequency by typing a value and pressing **Enter**
- Buttons for **Autopilot** (master), **ALT**, **HDG** and **Approach**, colored to follow the real state in the simulator
- Automatic connection to MSFS 2024; the panel closes together with the simulator
- Only one instance can run at a time

## Requirements

- Windows 10 or Windows 11 (64-bit)
- Microsoft Flight Simulator 2024 (SimConnect is part of the simulator)
- An aircraft with an autopilot (tested with the Cessna 172)

The installer is self-contained, so the .NET runtime does not have to be installed separately.

## Installation

1. Run `Install\MSFS_AP_Panel_Setup.exe`.
2. Follow the wizard. The default folder is `C:\Program Files\MSFS_AP_Panel`; you can also choose an installation for the current user only.
3. Optionally create a desktop shortcut.
4. Start **MSFS AP Panel** from the Start menu.

Start Microsoft Flight Simulator first and load a flight, then open the panel. If the simulator is not running, the panel shows a message and exits.

## Uninstallation

Use **Settings > Apps > Installed apps > MSFS AP Panel > Uninstall**, or the **Uninstall MSFS AP Panel** shortcut in the Start menu folder. All installed files and shortcuts are removed.

## Building from source

```powershell
dotnet build MSFS_AP_Panel.csproj -c Release -p:Platform=x64
```

To build the installer (requires [Inno Setup 6](https://jrsoftware.org/isinfo.php), e.g. `winget install JRSoftware.InnoSetup`):

```powershell
.\Install\build-installer.ps1
```

This publishes the app self-contained and writes `Install\MSFS_AP_Panel_Setup.exe`.

## More information

See the [User Guide](MSFS_AP_Panel-User-Guide.md) for a detailed description of every control, the input rules and troubleshooting.