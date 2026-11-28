# MSFS_AP_Panel – User Guide

MSFS_AP_Panel is a companion window for **Microsoft Flight Simulator 2024** that mirrors and controls the aircraft autopilot. It talks to the simulator through SimConnect.

## Contents

1. [Getting started](#getting-started)
2. [The window](#the-window)
3. [Entering values](#entering-values)
4. [Autopilot buttons](#autopilot-buttons)
5. [How the autopilot is driven](#how-the-autopilot-is-driven)
6. [Status bar](#status-bar)
7. [Troubleshooting](#troubleshooting)
8. [Limitations](#limitations)
9. [Uninstalling](#uninstalling)

## Getting started

1. Install the panel with `MSFS_AP_Panel_Setup.exe` (see the [README](README.md)).
2. Start MSFS 2024 and load a flight with an aircraft that has an autopilot.
3. Start **MSFS AP Panel**. It connects automatically; the status bar shows *Connected to MSFS 2024*.
4. If MSFS is not running, a message box "MSFS not found" appears and the program exits. Start the simulator first.

The panel closes automatically when MSFS is closed. Starting a second copy is not possible – the program reports that it is already running.

## The window

| Area | Purpose |
|------|---------|
| **Autopilot** button | Toggles the autopilot master |
| **ALT** group | Altitude tape (current altitude), target altitude field, vertical-speed field and bar, and the **ALT** button |
| **HDG** group | Heading tape (current heading), target heading field and the **HDG** button |
| **NAV1** group | NAV1 active frequency field and the **Approach** button |
| **Air Speed** group | Airspeed tape |
| Status bar | Connection state, hints and errors |

The tapes and the vertical-speed bar are display-only; they show the current values from the simulator.

## Entering values

All four input fields work the same way:

- **Type** a value, then press **Enter** to send it to the simulator.
- **Esc** discards your input and shows the simulator value again.
- Leaving the field (clicking elsewhere) also restores the simulator value.
- While you are typing, the field is not overwritten by incoming simulator data.
- Invalid input is rejected: the field is reset to the simulator value and a hint is shown in the status bar.

### Target altitude (ALT group)

Enter the altitude in feet, e.g. `3000`.

The panel sets the autopilot altitude target and a matching climb or descent rate of **+500 ft/min** (target above the current altitude) or **−500 ft/min** (target below). The autopilot flies to the target, captures it and then holds the altitude (ALT hold).

### Vertical speed (ALT group)

Enter the vertical speed in ft/min, e.g. `700` for a climb or `-700` for a descent.

Entering a value switches the autopilot to **vertical speed mode**. If altitude hold is active it is switched off first. The vertical-speed bar shows the current rate; positive is up, negative is down.

> If the aircraft is already at the selected altitude, the autopilot may immediately return to ALT hold.

### Target heading (HDG group)

Enter the heading in degrees. Values are normalized to 0–359 (for example `370` becomes `10`). The heading bug is set; use the **HDG** button to engage heading hold.

### NAV1 frequency (NAV1 group)

Enter the frequency in MHz, e.g. `110.50`. Both `.` and `,` are accepted as the decimal separator. The valid range is **108.00 – 117.95 MHz**; other values are rejected with the hint *NAV1 frequency outside 108.00 - 117.95*.

## Autopilot buttons

The buttons are colored according to the real state in the simulator, so they stay correct when you operate the autopilot from the cockpit.

| Button | Action |
|--------|--------|
| **Autopilot** | Toggles the autopilot master on/off |
| **ALT** | Toggles altitude hold |
| **HDG** | Toggles heading hold |
| **Approach** | Toggles approach mode (requires a valid NAV signal) |

## How the autopilot is driven

Setting a value alone does not engage a mode in MSFS 2024, so the panel combines SimConnect events with direct variable writes:

- **Values** (target altitude, vertical speed, heading bug, NAV1 frequency) are written directly to the simulator variables (`AUTOPILOT ALTITUDE LOCK VAR`, `AUTOPILOT VERTICAL HOLD VAR`, `AUTOPILOT HEADING LOCK DIR`, `NAV1` standby/active radio set).
- **Modes** (AP master, altitude hold, vertical speed, heading hold, approach hold) are switched with the corresponding autopilot events.
- NAV1 is sent in BCD format as required by SimConnect.

## Status bar

The status bar at the bottom shows the connection state (for example *Connected to MSFS 2024*) and short hints such as:

| Message | Meaning |
|---------|---------|
| `SimConnect not connected` | The connection to the simulator is not available |
| `Invalid target value` / `Invalid VS target value` / `Invalid heading value` / `Invalid NAV1 value` | The entered text is not a valid number |
| `NAV1 frequency outside 108.00 - 117.95` | NAV1 range violated |
| `Error ...` | A SimConnect call failed; the text contains the reason |

Long messages are shortened; the full text is shown as a tooltip.

## Troubleshooting

| Problem | Solution |
|---------|----------|
| "MSFS not found" at startup | Start MSFS 2024 and load a flight before opening the panel |
| Panel shows no values | Wait until the flight is fully loaded; make sure you are in a flight, not in the main menu |
| Entering ALT/VS does not change the aircraft | Switch the **Autopilot** master on first |
| Approach has no effect | A NAV signal is required: tune NAV1 to a localizer/ILS frequency within range |
| Autopilot behaves differently than expected | The panel follows the aircraft's own autopilot logic; some add-on aircraft use custom autopilots that do not respond to the standard variables |
| "The application is already running." | Another instance of the panel is already open |
| The panel does not start after installation | Reinstall; make sure `SimConnect.dll` exists in the installation folder |

## Limitations

- Developed and tested with MSFS 2024 and the default Cessna 172; other aircraft may behave differently.
- Approach mode needs a NAV signal.
- The panel controls the standard autopilot only; custom or third-party autopilots are not guaranteed to work.
- Some autopilot variables (for example the master and approach state) cannot be written directly and are changed through events only.

## Uninstalling

Open **Settings > Apps > Installed apps**, select **MSFS AP Panel** and choose **Uninstall**, or use the **Uninstall MSFS AP Panel** shortcut from the Start menu. The uninstaller removes the program files, shortcuts and the uninstall entry.
