using HidSharp;

namespace Battray.Providers;

/// <summary>
/// Lê a bateria do headset SteelSeries Arctis 9 pelo dongle sem fios, sem o SteelSeries GG.
///
/// Protocolo (o mesmo que o projeto HeadsetControl usa), na interface 0 do dongle:
///   pedido:   00 20                          (report id 0 + comando 0x20)
///   resposta: [1] ligação: 0x03 = headset ligado; 0x04 = desligado (o dongle repete a
///                 última bateria que conhece); 0x00 = não emparelhado. Não vem do
///                 HeadsetControl: foi observado num Arctis 9 real (dongle 1038:12C0).
///             [3] bateria, de 0x64 (0%) a 0x9A (100%); a carregar passa de 0x9A
///             [4] estado: 0x01 = carregando
/// Os índices acima não contam o report id; no HidSharp a resposta começa com ele (0x00),
/// por isso no buffer lido tudo fica uma posição à frente.
/// </summary>
public sealed class ArctisProvider : IBatteryProvider
{
    private const int SteelSeriesVid = 0x1038;
    private static readonly int[] Pids = [0x12C0, 0x12C2, 0x12C4]; // 12C0: visto num Arctis 9 real; 12C2/12C4: lista do HeadsetControl

    private const byte BatteryMin = 0x64;
    private const byte BatteryMax = 0x9A;
    private const byte Charging = 0x01;
    private const byte LinkUnpaired = 0x00;
    private const byte LinkOff = 0x04;

    private static readonly bool Debug = Environment.GetEnvironmentVariable("BATTRAY_DEBUG") == "1";

    public string Name => "Arctis 9";

    public BatteryReading? ReadBattery()
    {
        var devices = DeviceList.Local.GetHidDevices(SteelSeriesVid)
            .Where(d => Pids.Contains(d.ProductID) && d.DevicePath.Contains("mi_00", StringComparison.OrdinalIgnoreCase));

        foreach (var dev in devices)
        {
            int outLen;
            try { outLen = dev.GetMaxOutputReportLength(); } catch { continue; }
            if (outLen < 2) continue;

            HidStream s;
            try { s = dev.Open(); } catch { continue; }

            using (s)
            {
                s.ReadTimeout = 500;
                var tx = new byte[outLen];
                tx[1] = 0x20;
                try { s.Write(tx); } catch { continue; }

                var deadline = DateTime.UtcNow.AddMilliseconds(1500);
                while (DateTime.UtcNow < deadline)
                {
                    byte[] rx;
                    try { rx = s.Read(); }
                    catch (TimeoutException) { continue; }
                    catch (IOException) { break; }

                    if (Debug) Console.WriteLine($"  arctis rx {Convert.ToHexString(rx, 0, Math.Min(rx.Length, 13))}");
                    if (rx.Length < 6) continue;
                    return Parse(rx[2], rx[4], rx[5]);
                }
            }
        }
        return null;
    }

    private BatteryReading? Parse(byte link, byte raw, byte state)
    {
        // Headset desligado ou não emparelhado: o dongle responde, mas não há leitura atual.
        if (link is LinkUnpaired or LinkOff || raw == 0) return null;

        // A carregar, o valor passa de 0x9A (visto 0xA4 com o GG a mostrar 100%): limita a 0..100.
        int pct = Math.Clamp((int)Math.Round((raw - BatteryMin) * 100.0 / (BatteryMax - BatteryMin)), 0, 100);
        var status = state == Charging
            ? (pct >= 100 ? ChargeStatus.Full : ChargeStatus.Charging)
            : ChargeStatus.Discharging;
        return new BatteryReading(Name, pct, status, $"estado 0x{state:X2}");
    }
}
