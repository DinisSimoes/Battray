using HidSharp;

namespace Battray.Providers;

/// <summary>
/// Lê a bateria do teclado AULA F75 pelo dongle 2.4GHz (3554:FA09).
///
/// Protocolo (descoberto por captura USB do driver oficial):
///   canal do fabricante: coleção HID page 0xFF02, relatório 0x13 de 20 bytes
///   último byte = soma dos 19 anteriores (mod 256)
///   pedido:   13 05 01 00 00 ... 19
///   resposta: 13 05 01 00 0A 03 ...            (identificação do dispositivo)
///             13 0A 01 00 04 05 [pct] [flags] ... (bateria)
///   flags: bit 0x10 = cabo conectado / carregando (observado durante a carga)
/// </summary>
public sealed class AulaProvider : IBatteryProvider
{
    private const int Vid = 0x3554;
    private const int Pid = 0xFA09;
    private const byte ReportId = 0x13;
    private const byte CmdQuery = 0x05;
    private const byte MsgBattery = 0x0A;

    public string Name => "AULA F75";

    public BatteryReading? ReadBattery()
    {
        var dev = DeviceList.Local.GetHidDevices(Vid, Pid).FirstOrDefault(IsVendorChannel);
        if (dev is null) return null;

        HidStream s;
        try { s = dev.Open(); } catch { return null; }

        using (s)
        {
            s.ReadTimeout = 300;

            var tx = new byte[20];
            tx[0] = ReportId; tx[1] = CmdQuery; tx[2] = 0x01;
            tx[19] = Checksum(tx);
            try { s.Write(tx); } catch { return null; }

            var rx = new byte[20];
            var deadline = DateTime.UtcNow.AddMilliseconds(2000);
            while (DateTime.UtcNow < deadline)
            {
                int n;
                try { n = s.Read(rx, 0, rx.Length); }
                catch (TimeoutException) { continue; }
                catch (IOException) { return null; }

                if (n < 20 || rx[0] != ReportId || rx[1] != MsgBattery) continue;
                if (rx[4] != 0x04 || rx[5] != 0x05) continue;
                if (rx[19] != Checksum(rx)) continue;

                int pct = rx[6];
                if (pct > 100) return null;
                bool cable = (rx[7] & 0x10) != 0;
                var status = cable ? (pct >= 100 ? ChargeStatus.Full : ChargeStatus.Charging) : ChargeStatus.Discharging;
                return new BatteryReading(Name, pct, status, $"flags 0x{rx[7]:X2}");
            }
        }
        return null;
    }

    private static bool IsVendorChannel(HidDevice d)
    {
        try
        {
            return d.GetMaxOutputReportLength() == 20 &&
                   d.GetReportDescriptor().OutputReports.Any(r => r.ReportID == ReportId);
        }
        catch { return false; }
    }

    private static byte Checksum(byte[] p)
    {
        byte sum = 0;
        for (int i = 0; i < 19; i++) sum += p[i];
        return sum;
    }
}
