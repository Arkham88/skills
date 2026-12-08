# DeviceFlow for Mac

The Mac version of DeviceFlow. It has the same layout as the Windows app: **My Devices** and
**Other Devices**, a Bluetooth section, the menu bar menu, nicknames, and the "Now connected" pop-up.
A few things work differently because macOS works differently (see below).

## Supported macOS versions

- macOS 25 or later: the current release and the two before it (assuming macOS 27 is current).
- Apple silicon and Intel Macs (the app is built as a universal binary).

## Build

On a Mac with Xcode command-line tools installed:

```sh
cd apps/DeviceFlowMac
./scripts/make-app.sh
open build/DeviceFlow.app
```

The GitHub Actions workflow `.github/workflows/deviceflow-mac.yml` does the same on every push that
changes this folder, and uploads `DeviceFlow-macOS.zip`.

## What works, and what doesn't

| Feature | How | Notes |
|---|---|---|
| Paired Bluetooth devices, connected or not | IOBluetooth | Connect and Disconnect keep the device paired. |
| Forget a Bluetooth device | IOBluetooth | Removes the pairing. |
| Find and add nearby Bluetooth devices | IOBluetooth inquiry | Finds classic Bluetooth devices in pairing mode. Low Energy-only devices may not show up. |
| Confirm a pairing number | Pairing dialog | Devices that need a typed PIN must be paired once in Bluetooth settings. |
| Turn Bluetooth on or off | **Not possible** | macOS doesn't allow apps to change this. The app opens Bluetooth settings instead. |
| Printers: default, pause/resume, cancel jobs, test page | CUPS (`lpoptions`, `cupsdisable`, `cancel`, `lp`) | Setting the default only changes it for your user account. Pause, resume, cancel and removing need your password, which macOS asks for. |
| Add network printers | Bonjour (`_ipp._tcp`) and `lpadmin` | Adding needs your password. |
| Nicknames | Saved in the app's preferences | Shown in DeviceFlow only. |
| Start at login | `SMAppService` | Turn on under "Start DeviceFlow at login" in the menu. |

## Signing and first launch

The build is signed with an ad-hoc signature, which runs on the Mac that built it. Other Macs will show a
warning that the developer can't be verified. Removing it needs an Apple Developer account (signing and
notarization), which isn't set up yet.

## Layout

```
Sources/DeviceFlowMac/
  DeviceFlowApp.swift      App entry: main window and menu bar icon
  AppModel.swift           All state and actions
  BluetoothService.swift   Bluetooth: paired devices, connect, pairing, nearby search
  PrinterService.swift     Printers (CUPS) and network printer discovery (Bonjour)
  Shell.swift              Running tools, and running them with administrator rights
  Model.swift              Device types and device items
  Views.swift              Main window, rows, rename/"Now connected" sheet, menu bar menu
Resources/AppIcon.iconset  The Loop icon at every size (converted to .icns by the build)
scripts/make-app.sh        Builds the app bundle and zip
Info.plist                 App name, version, and permission explanations
```
