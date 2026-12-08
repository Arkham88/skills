# DeviceFlow

A small Windows app that lives in the notification area (system tray) and gives you
**one-click control of Bluetooth devices and printers**.

Designed to be easy for anyone: large text and buttons, plain words, and a short explanation
the first time Windows asks for permission. Light and dark mode follow your Windows setting automatically.

## What it does

**From the tray icon** (right-click):
- Turn Bluetooth on or off.
- Click any Bluetooth device to connect or disconnect it. Connected devices are listed first.
- Pick your default printer in one click.
- For each printer: pause/resume, cancel waiting documents, or see what's printing.
- **Add a device…** opens the window, where nearby devices appear under Other Devices.
- Choose **Appearance**: Match Windows (default), Light or Dark.
- Turn "Start with Windows" on or off.

Left-click the icon to open the main window. The icon (a flowing loop) is blue when Bluetooth is on and grey when it's off.
Hover over it to see how many devices are connected and which printer is the default.

**In the main window:**
- **Bluetooth** on/off switch at the top.
- **My Devices**: every Bluetooth device and printer set up on this PC, grouped by type (Headphones & speakers,
  Keyboards, Mice, Game controllers, Phones, Printers, Computers, Other devices). A symbol on the left shows
  whether each one is connected right now: a green circle with a white check, or an empty grey circle.
  - Bluetooth devices: **Connect/Disconnect** and **Forget**.
  - Printers: **Set default**, **Pause/Resume**, **Forget** and **More** (see what's printing, cancel waiting
    documents, print a test page). Offline printers say "Offline (is it turned on?)".
  - **Click a device's name to rename it** to something memorable, like "Kitchen printer".
- **Other Devices**: new devices nearby, found while the window is open: Bluetooth devices in pairing mode and
  network printers. Click **Add**. DeviceFlow handles PIN and number-check prompts, then shows a big green
  check with "Now connected" and offers to give the device a name you'll remember (or **Skip**).
- **Forget** removes a device or printer after a Yes/No question. It can be added again later.

Nicknames are kept in DeviceFlow's settings, so they show in DeviceFlow (window and tray menu) but don't
change the name Windows and other apps use.

## Light on resources, and what happens when it's closed

- DeviceFlow doesn't keep your devices connected; **Windows does**. DeviceFlow only asks Windows to make
  changes (connect, disconnect, set default printer…). Your devices keep working the same whether DeviceFlow
  is running, closed, or uninstalled.
- Closing the window frees it completely; only the small tray icon keeps running. While the window is closed
  there's no polling and no searching for devices: Bluetooth changes arrive as notifications from Windows.
  Searching for new devices runs only while the window is open.
- Exiting or closing DeviceFlow never undoes anything. Pairings, the default printer, paused printers and the
  Bluetooth on/off state stay as they are. The only files DeviceFlow writes are
  `%AppData%\DeviceFlow\settings.json` (theme and nicknames) and, if you turn it on, a "Start with Windows"
  entry for your user account.
- One thing to know: a Bluetooth device you **Disconnect** with DeviceFlow stays disconnected (even after a
  restart) until you click **Connect**, because of how disconnecting works (see below). If DeviceFlow is ever
  removed, such a device can be turned back on in Device Manager.

DeviceFlow was previously called DeviceDock. On first start it picks up DeviceDock's settings (theme and
nicknames) and its "Start with Windows" entry, so nothing needs setting up again.

## Requirements

- **Windows 11** (all versions) or **Windows 10 version 1809 or later** (October 2018 update, build 17763 or newer).
  **Windows only**: it doesn't run on macOS or Linux.
- **Windows 7, 8 and 8.1 aren't supported.** Their Bluetooth and printer features are missing or too old
  for DeviceFlow's code, and Microsoft no longer supports them.
- To build: the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).
  The published single-file `.exe` needs nothing installed, not even the .NET runtime.
  Dark title bars need Windows 10 1809 or later; on older builds the windows just keep the light title bar.

## Build and run

```powershell
cd apps\DeviceFlow
dotnet run
```

Make a single `.exe` you can copy anywhere:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

The GitHub Actions workflow `.github/workflows/deviceflow.yml` does the same on every push that changes
this folder. Download the result from the run's **Artifacts** section (`DeviceFlow-win-x64`).

Windows SmartScreen may warn about an unsigned app the first time you run it. Choose **More info → Run anyway**.

## How it works, and its limits

| Action | How | Admin prompt? |
|---|---|---|
| Bluetooth on/off | `Windows.Devices.Radios` | No |
| List paired devices and connection state | `Windows.Devices.Bluetooth` | No |
| **Disconnect** a device | Turns off the device's entries in Device Manager (`Disable-PnpDevice`). The pairing is kept. | **Yes** |
| **Connect** a device | Turns those entries back on (or off and on again), which makes Windows reconnect | **Yes** |
| Remove (unpair) | `DeviceInformation.Pairing.UnpairAsync` | No |
| Pair a new device | `DeviceInformation.Pairing.Custom.PairAsync` | No |
| Printer list, set default, test page | WMI `Win32_Printer` | No |
| Pause/resume, clear queue, remove | WMI `Win32_Printer` | Only if Windows refuses as a normal user |

- **Why connect/disconnect asks for admin rights:** Windows has no public API that lets apps disconnect a
  Bluetooth device while keeping it paired. DeviceFlow uses the most reliable workaround, which is the
  same as disabling the device in Device Manager. A device that DeviceFlow disconnected shows as
  **Not connected**, and stays disconnected until you click **Connect**. The first time, DeviceFlow explains
  the Windows prompt in plain words. To avoid the prompt each time, run DeviceFlow as administrator.
- **Connect** only works if the device is on and in range. Some devices (especially phones) connect only when
  they're in use.
- **Adding printers** finds printers that announce themselves with WSD, plus Bluetooth printers. Some
  printers (for example ones that only use IPP/AirPrint or need a vendor driver) only appear in Windows
  settings. Use the **Windows printer settings** link for those.
- If Bluetooth can't be switched on or off, check that **Settings → Privacy & security → Radios →
  Let apps control device radios** is on.

## Project layout

```
App.xaml(.cs)            Startup, single instance, tray, refresh timer
Services/DeviceHub.cs    Shared state and every one-click action (used by both window and tray)
Services/BluetoothService.cs   Radio, paired devices, connect / disconnect / remove
Services/PrinterService.cs     Printers through WMI
Services/DiscoveryService.cs   Finding and pairing new devices
Services/Elevation.cs          Running PowerShell with a UAC prompt when needed
Services/StartupService.cs     "Start with Windows" (per-user Run key)
Services/ThemeService.cs       Light/dark mode, following Windows by default
Services/SettingsService.cs    Preferences in %AppData%\DeviceFlow\settings.json
Tray/                    Tray icon and its menu
Views/                   Main window, Add-device window, PIN dialog, styles
Views/Themes/            Light.xaml and Dark.xaml colour sets
Assets/                  App and tray icons (.ico); Assets/Source has the SVG originals (the "-small" drawings, with bolder lines, are used for 16-24 px)
```

## Installing

Download `DeviceFlow-Setup-0.1.0.exe` from the latest build (GitHub Actions, "DeviceFlow build") and run it.
It installs to Program Files, adds Start menu entries, and offers an optional desktop shortcut. Uninstall
it from Windows Settings > Apps. Uninstalling also removes "Start with Windows" if it was on.

The portable `DeviceFlow.exe` from the same build still works without installing.

## Light and dark

The main window has an **Appearance** switch with three choices: **Match Windows** (the default),
**Light** and **Dark**. The tray icon's Appearance menu offers the same choices, and both stay in step.
