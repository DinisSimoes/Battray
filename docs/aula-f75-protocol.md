# AULA F75 battery protocol (2.4 GHz)

[Português](protocolo-aula-f75.md) · **English**

We found no official documentation for this protocol. Everything here was observed on **one** F75 keyboard by capturing the official driver's USB traffic, and it may differ on other models or firmware versions.

## Where to read

| Item | Value |
|---|---|
| Dongle | `3554:FA09` |
| HID collection | usage page `0xFF02`, usage `0x0002` |
| Report | ID `0x13`, 20 bytes, input and output |
| Last byte | sum of the previous 19, modulo 256 |

## Requesting the battery level

Send this output report:

```
13 05 01 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 19
```

The keyboard answers with two messages. The first identifies the device:

```
13 05 01 00 0A 03 00 00 00 03 C2 01 00 00 00 00 00 00 00 EC
```

The second carries the battery level:

```
13 0A 01 00 04 05 60 01 00 00 00 00 00 00 00 00 00 00 00 88
                  │  └─ state
                  └──── percentage (0x60 = 96%)
```

| Byte | Content |
|---|---|
| 0 | report ID, `0x13` |
| 1 | message type, `0x0A` |
| 4 and 5 | `04 05` in the battery message |
| 6 | percentage, 0 to 100 |
| 7 | state: bit `0x10` is set while the cable is connected |
| 19 | checksum |

The same `0x0A` type also arrives with `04 02` in bytes 4 and 5, around the moments when the cable is moved. Check bytes 4 and 5 before reading the percentage.

## Observed behavior

- **On the cable, with the switch set to 2.4 GHz,** the keyboard sends its battery level on its own about every 24 seconds.
- **Without the cable,** we saw nothing sent on its own in 45 seconds of listening. You have to ask.
- **Charging stops at 99%** and only moved to 100% after the cable was unplugged and plugged back in.
- **Fn + B** shows the level on the number keys but produces no traffic on the dongle.
- **After sitting idle,** the keyboard may not answer until it is used again.

## Still unknown

- The meaning of the other bits in byte 7. We saw `0x01` without the cable, and `0x10`, `0x01` and `0x11` while charging.
- The `13 07 01 ... 1B` command, which the driver sends before `05`. The answer was `13 07 01 00 01 01 ... 1D`. It is not needed to read the battery.
- Feature report `0x06`, on usage page `0xFF04`. One of its bytes looked like the battery level, but it did not change while charging.

The implementation is in [AulaProvider.cs](../Battray.Core/Providers/AulaProvider.cs).
