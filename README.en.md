<img src="docs/img/logo.png" width="96" alt="Battray icon">

# Battray

[Português](README.md) · **English**

Shows the battery level of the **Logitech PRO X Superlight 2** mouse, the **AULA F75** keyboard and **Bluetooth headphones** of any brand in the Windows system tray, without G HUB or the AULA driver.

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
Superlight 2: 89% (descarregando)
AULA F75: 88% (descarregando)
Fone: não encontrado / sem resposta
```

## Supported devices

| Device | Connection | USB (VID:PID) |
|---|---|---|
| Logitech PRO X Superlight 2 | LIGHTSPEED receiver | `046D:C547` |
| Logitech PRO X Superlight 2 | USB cable | `046D:C094` |
| AULA F75 | 2.4 GHz dongle | `3554:FA09` |
| Bluetooth headphones and headsets | Bluetooth | any brand |

The F75 is only read with its switch set to **2.4 GHz**. Bluetooth and wired modes are not supported. Other models from the same brands have not been tested.

The headphones icon shows the battery level Windows itself keeps for Bluetooth devices, the same one shown in **Settings > Bluetooth & devices**. It works with any headphones that report their battery to Windows. With no headphones connected, the icon is gray. With more than one, the first one found is shown. The icon's tooltip shows the headphones' name.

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

**The headphones icon stays gray while they are connected.** Check whether Windows shows their battery in Settings > Bluetooth & devices. If Windows does not, the headphones do not report it, and Battray cannot read it either.

**I can't see the icons.** Windows 11 hides new icons behind the `^` arrow. Drag them to the taskbar to keep them visible.

## Documentation

- [AULA F75 battery protocol](docs/aula-f75-protocol.md): how the reading was found, and the message format.
- [Development guide](docs/development.md): code layout and how to add a device.

## License

[MIT](LICENSE). USB access uses the [HidSharp](https://www.nuget.org/packages/HidSharp) library, licensed under Apache 2.0.

Independent project, not affiliated with Logitech or AULA. Trademarks belong to their owners.
