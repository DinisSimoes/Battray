# Development guide

[Português](desenvolvimento.md) · **English**

## Layout

| Folder | Content |
|---|---|
| `Battray.Core` | battery reading, one class per manufacturer |
| `Battray.Tray` | system tray app (WinForms) |
| `Battray.Cli` | terminal version |
| `assets` | program icon and its generator (`IconGen`) |

The executables' version, company and copyright are set in `Directory.Build.props`. Code comments are in Portuguese.

## Adding a device

1. In `Battray.Core/Providers`, create a class that implements `IBatteryProvider`. Its `ReadBattery()` method returns the percentage and status, or `null` if the device does not answer.
2. Add the class to the `devices` list in `Battray.Tray/TrayContext.cs` and to the `providers` list in `Battray.Cli/Program.cs`.
3. If it is neither a mouse nor a keyboard, draw a new icon in `Battray.Tray/DeviceIcons.cs`.

`ReadBattery()` runs off the UI thread and may take a few seconds. Windows limits the icon tooltip to 127 characters, and the legend already uses most of that, so keep names short.

## Reading the Superlight 2

The mouse uses Logitech's HID++ 2.0 protocol, with 20-byte `0x11` reports:

1. Function 0 of the root feature returns the index of feature `0x1004` (Unified Battery).
2. Function 1 of that feature returns the percentage and charging status.

The device index is `1` through the receiver and `0xFF` over the cable. Each request uses a different software ID. Without that, a late answer can be mistaken for the answer to the next request and produce a wrong percentage.

To see the messages exchanged with the mouse:

```powershell
$env:BATTRAY_DEBUG = '1'
dotnet run --project Battray.Cli
```

## Reading Bluetooth headphones

The headphones do not use a vendor protocol. Windows keeps the battery level of Bluetooth devices in property `{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2` of one of the device's `BTHENUM` nodes, usually the Hands-Free one. `BluetoothBatteryProvider` reads it through SetupAPI.

The value is still stored after the headphones disconnect. So they only count as connected while an audio output (class `AudioEndpoint`) is present in the same device container (`ContainerId`).

Besides the reading every 2 minutes, the tray receives `WM_DEVICECHANGE` and reads everything again 3 seconds after a USB or Bluetooth device is connected or disconnected.

## Icons

Tray icons are drawn on a 16×16 grid, because that is their size when the display is at 100% scale. To generate an image with every style and state:

```powershell
dotnet build Battray.Tray
.\Battray.Tray\bin\Debug\net8.0-windows\Battray.exe --preview-icons preview
```

To regenerate the README image (`docs/img/tray-icons.png`), with every device in each color:

```powershell
.\Battray.Tray\bin\Debug\net8.0-windows\Battray.exe --readme-image docs\img\tray-icons.png
```

To regenerate the program icon, run `dotnet run` inside `assets/IconGen`.

## Before publishing

Close any running Battray, because Windows will not overwrite an executable in use. The build also leaves a copy of the program in `Battray.Tray/bin/Release`; only create shortcuts to the version in `dist`.
