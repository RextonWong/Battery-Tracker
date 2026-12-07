# Battery Tracker

Battery Tracker is a Windows 11 tray app for checking the batteries of connected wireless peripherals. Open `BatteryTracker.exe` to see the device list, or click its battery icon beside the clock. Windows may put the icon under **Show hidden icons**.

- Headphones, mice, keyboards, and speakers have distinct Windows Fluent icons with a small battery status dot. The dot is green at 75–100%, yellow at 50–74%, orange at 25–49%, and red below 25%. Gray means the battery level is unavailable.
- Select a device to pin it or set a nickname. Hover over a pinned icon to see its exact battery percentage and device name. Nicknames help distinguish two devices of the same model.
- Right-click a tray icon for quick access to battery readings, settings, and **Exit**.
- The list updates as devices connect and disconnect. A LIGHTSPEED mouse can take a few seconds to disappear after it is switched off.
- **Start with Windows** is enabled on first launch for the current user. Sign-in starts the app quietly in the tray. Disable this option in the device list or tray menu. Extract the executable to a permanent folder before launching it so Windows can find it at sign-in.
- **Refresh now** checks immediately. **View check errors** appears when a device check fails.

## Verified devices

| Device | Connection | Battery source |
| --- | --- | --- |
| Lucky65 keyboard | Bluetooth LE | Windows device battery property |
| Edifier W830NB headphones | Bluetooth Classic | Windows Hands-Free battery property |
| Logitech G304 LIGHTSPEED mouse | 2.4 GHz, receiver `046D:C53F` | Logitech HID++ Battery Status |

Other connected Bluetooth peripherals may report a reading through Windows. Bluetooth battery values reflect the last refresh Windows received from the device. A device without a readable value shows **Battery unavailable**. The Windows hardware test covers the three models above. The 2.4 GHz adapter currently targets the listed receiver.

## Build on Windows 11 x64

The build uses the Windows-provided .NET Framework compiler and WinRT metadata. Run these from the project directory in PowerShell.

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

For a hardware diagnostic, write one scan to `build\scan.txt` without starting the tray or changing startup settings.

```powershell
Start-Process -FilePath .\build\BatteryTracker.exe -ArgumentList '--scan', '.\build\scan.txt' -Wait
```

```powershell
Get-Content .\build\scan.txt
```
