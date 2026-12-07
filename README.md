## Battery Tracker

Battery Tracker is a Windows 11 tray app that shows the battery levels of connected Bluetooth peripherals and supported 2.4 GHz devices. Pin a mouse, keyboard, headset, or speaker beside the clock to see its charge at a glance. The device icon identifies what it is, the colored dot shows its battery level, and hovering reveals the exact percentage and device name.

## Get started

1. Download the [Windows x64 ZIP](https://github.com/RextonWong/Battery-Tracker/blob/main/github-upload/BatteryTracker-win-x64.zip) and extract it to a folder you plan to keep.
2. Open `BatteryTracker.exe` to see connected devices. Select a device and click **Pin to tray** to add its icon.
3. Hover over a pinned icon for the battery percentage, or click it to open the device list. If you can't see the icon beside the clock, check **Show hidden icons**.

The device list updates automatically as peripherals connect and disconnect. Use **Edit nickname** to tell identical models apart, or **Refresh now** to check immediately. **Start with Windows** is enabled on first launch and can be turned off in the app. Right-click a tray icon and choose **Exit** to stop the app for the current session.

## Battery colors

| Dot | Battery level |
| --- | --- |
| Green | 75–100% |
| Yellow | 50–74% |
| Orange | 25–49% |
| Red | 0–24% |
| Gray | Reading unavailable |

## Verified devices

| Device | Connection | How the app reads it |
| --- | --- | --- |
| Lucky65 keyboard | Bluetooth LE | Windows device battery property |
| Edifier W830NB headphones | Bluetooth Classic | Windows Hands-Free battery property |
| Logitech G304 LIGHTSPEED mouse | 2.4 GHz, receiver `046D:C53F` | Logitech HID++ Battery Status |

Other Bluetooth peripherals can show a charge level when Windows exposes one. Bluetooth readings reflect the last value Windows received. For 2.4 GHz devices, support currently targets the Logitech receiver listed above. Its mouse can take a few seconds to disappear from the list after it powers off while the receiver stays plugged in.

The G304 can report an estimated battery percentage even with a replaceable AA cell. Battery Tracker queries the mouse through its receiver and displays the value the mouse returns.

## Build on Windows 11 x64

The project uses C#, Windows Forms, and Windows Runtime device APIs. The build script uses the .NET Framework compiler and WinRT metadata provided by Windows.

Run the following from the folder that contains `Build.ps1`. In this GitHub repository, that folder is `github-upload`.

```powershell
.\Build.ps1
```

```powershell
.\build\BatteryTracker.exe
```

Build the release ZIP at `dist\BatteryTracker-win-x64.zip`.

```powershell
.\Build.ps1 -Package
```

## Diagnose a device

If a device is missing or its battery is unavailable, confirm it is connected in Windows and click **Refresh now**. Use **Check details** in the device window if it appears.

To capture a one-time scan without starting the tray app, run these lines in PowerShell from the folder that contains `Build.ps1`.

```powershell
$report = Join-Path (Get-Location) 'build\scan.txt'
Start-Process -FilePath .\build\BatteryTracker.exe -ArgumentList @('--scan', ('"' + $report + '"')) -Wait
Get-Content -LiteralPath $report
```
