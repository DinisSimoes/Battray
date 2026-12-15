<img src="docs/img/logo.png" width="96" alt="Battray icon">

# Battray

[Português](README.md) · **English**

Shows the battery level of the **Razer DeathAdder V2 Pro** mouse, the **Logitech MX Keys** keyboard and the headset (**SteelSeries Arctis 9** or **UGREEN HiTune Max5c**) in the Windows system tray, without Razer Synapse, Logi Options+ or SteelSeries GG.

Fork of [dellabeneta/Battray](https://github.com/dellabeneta/Battray), which read the Logitech PRO X Superlight 2 and the AULA F75. The code for those two is still here (`LogitechProvider.Superlight2()` and `AulaProvider`), just not wired into the tray.

![Tray icons in each state](docs/img/tray-icons.png)

Each device has its own icon, and the color shows the level:

| Color | Meaning |
|---|---|
| White | above 50% |
| Yellow | 21 to 50% |
| Red | 20% or less |
| Green | charging |
| Gray | no reading |

The app's interface is in Brazilian Portuguese.

## Usage

- **Hover over an icon:** shows the percentage, the status and the color legend.
- **Left-click:** reads the battery right away. Otherwise it reads every 2 minutes.
- **Right-click:** opens a menu with the time of the last reading, *Atualizar agora* (refresh now), *Iniciar com o Windows* (start with Windows) and *Sair* (exit).

There is also a terminal version, which reads once and exits:

```
> Battray-cli.exe
DeathAdder: 18% (descarregando)
MX Keys: 50% (descarregando)
Arctis 9: 100% (carga completa)
```

## Supported devices

| Device | Connection | USB (VID:PID) |
|---|---|---|
| Razer DeathAdder V2 Pro | HyperSpeed dongle | `1532:007D` |
| Razer DeathAdder V2 Pro | USB cable | `1532:007C` |
| Logitech MX Keys | Unifying receiver | `046D:C52B` / `046D:C532` |
| Logitech MX Keys | Bolt receiver | `046D:C548` |
| Logitech MX Keys | Bluetooth | `046D:B35B` |
| SteelSeries Arctis 9 | wireless dongle | `1038:12C0` |
| UGREEN HiTune Max5c | Bluetooth | — |

Tested with the DeathAdder V2 Pro on its dongle and the MX Keys (full size, PT-PT) on a Unifying receiver. The MX Keys reports battery in steps (for example 50%), not to the exact percent.

The headset has a single icon: it shows the Arctis 9 when it is on, otherwise the UGREEN. With neither connected, the icon is gray. The UGREEN battery is the one Windows itself keeps for Bluetooth devices (the one in Settings > Bluetooth). When a USB or Bluetooth device is connected or disconnected, Battray reads everything again after 3 seconds.

## Build

You need 64-bit Windows and the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
git clone https://github.com/dellabeneta/Battray.git
cd Battray
dotnet publish Battray.Tray -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o dist
dotnet publish Battray.Cli -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o dist
```

Use the executables in the `dist` folder. To run on another PC, install the .NET 8 Desktop Runtime there, or build with `--self-contained true` for a larger file with no dependencies.

## Windows warning on first run

The first time you open the executables from the Releases page, Windows may show the message **"Windows protected your PC"**. It appears because the files are not digitally signed.

Battray is a small project made for personal use, and the cost of a signing certificate would not make sense for it.

To open it anyway, click **More info** and then **Run anyway**. If you would rather not trust a prebuilt executable, all the code is here and you can build your own, as explained above.

## Common questions

**An icon stays gray right after login.** The device is probably asleep, or the dongle has not answered yet. Battray tries again every 5 seconds, up to 12 times, and then every 2 minutes.

**The F75 stops at 99% while plugged in.** That is how the keyboard reports its charge. In our test it only moved to 100% after the cable was unplugged and plugged back in.

**I can't see the icons.** Windows 11 hides new icons behind the `^` arrow. Drag them to the taskbar to keep them visible.

## Documentation

- [AULA F75 battery protocol](docs/aula-f75-protocol.md): how the reading was found, and the message format.
- [Development guide](docs/development.md): code layout and how to add a device.

## License

[MIT](LICENSE). USB access uses the [HidSharp](https://www.nuget.org/packages/HidSharp) library, licensed under Apache 2.0.

Independent project, not affiliated with Logitech or AULA. Trademarks belong to their owners.
