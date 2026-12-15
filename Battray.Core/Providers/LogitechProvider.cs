using HidSharp;

namespace Battray.Providers;

/// <summary>
/// Lê a bateria de mouses Logitech via HID++ 2.0 pelo receptor LIGHTSPEED.
/// Testado com o PRO X Superlight 2 (receptor 046D:C547).
/// </summary>
public sealed class LogitechProvider : IBatteryProvider
{
    private const int LogitechVid = 0x046D;
    private const int LightspeedPid = 0xC547;  // receptor sem fio
    private const int WiredPid = 0xC094;       // Superlight 2 no cabo USB
    private const byte ReportLong = 0x11;  // HID++ long report (20 bytes)
    private static byte _swId;             // software id (identifica nossas requisições nas respostas)

    private const ushort FeatureUnifiedBattery = 0x1004;
    private const ushort FeatureBatteryStatus = 0x1000;
    private const ushort FeatureBatteryVoltage = 0x1001;

    private static readonly bool Debug = Environment.GetEnvironmentVariable("BATTRAY_DEBUG") == "1";

    public string Name => "Superlight 2";

    public BatteryReading? ReadBattery()
    {
        // 1) Cabo: com o cabo conectado o mouse vira um dispositivo USB próprio
        //    (046D:C094) e para de responder pelo receptor. Índice HID++ 0xFF = direto.
        var wired = Read(WiredPid, [0xFF]);
        if (wired is not null) return wired;

        // 2) Sem fio: receptor Lightspeed, dispositivo pareado no índice 1 (até 6).
        return Read(LightspeedPid, [1, 2, 3, 4, 5, 6]);
    }

    private BatteryReading? Read(int pid, byte[] deviceIndexes)
    {
        var hid = DeviceList.Local.GetHidDevices(LogitechVid, pid)
            .FirstOrDefault(d => { try { return d.GetMaxOutputReportLength() == 20; } catch { return false; } });
        if (hid is null) return null;

        HidStream stream;
        try { stream = hid.Open(); } catch { return null; }

        using (stream)
        {
            stream.ReadTimeout = 500;
            var giveUp = DateTime.UtcNow.AddSeconds(6); // teto total de espera

            foreach (var dev in deviceIndexes)
            {
                // O mouse pode estar "dormindo" e perder a 1ª requisição: tenta a
                // leitura em % algumas vezes antes de cair para a de tensão (mV).
                for (int attempt = 0; attempt < 3 && DateTime.UtcNow < giveUp; attempt++)
                {
                    var pct = TryUnifiedBattery(stream, dev) ?? TryBatteryStatus(stream, dev);
                    if (pct is not null) return pct;
                }
                if (DateTime.UtcNow >= giveUp) return null;
                var mv = TryBatteryVoltage(stream, dev);
                if (mv is not null) return mv;
            }
        }
        return null;
    }

    private BatteryReading? TryUnifiedBattery(HidStream s, byte dev)
    {
        var idx = GetFeatureIndex(s, dev, FeatureUnifiedBattery);
        if (idx is not > 0) return null;

        var r = Request(s, dev, idx.Value, 1); // get_status
        if (r is null) return null;

        var status = r[2] switch
        {
            0 => ChargeStatus.Discharging,
            1 or 2 => ChargeStatus.Charging,
            3 => ChargeStatus.Full,
            4 => ChargeStatus.Error,
            _ => ChargeStatus.Unknown,
        };
        return new BatteryReading(Name, r[0], status);
    }

    private BatteryReading? TryBatteryStatus(HidStream s, byte dev)
    {
        var idx = GetFeatureIndex(s, dev, FeatureBatteryStatus);
        if (idx is not > 0) return null;

        var r = Request(s, dev, idx.Value, 0);
        if (r is null) return null;

        var status = r[2] switch
        {
            0 => ChargeStatus.Discharging,
            1 or 2 => ChargeStatus.Charging,
            3 => ChargeStatus.Full,
            _ => ChargeStatus.Unknown,
        };
        return new BatteryReading(Name, r[0], status);
    }

    private BatteryReading? TryBatteryVoltage(HidStream s, byte dev)
    {
        var idx = GetFeatureIndex(s, dev, FeatureBatteryVoltage);
        if (idx is not > 0) return null;

        var r = Request(s, dev, idx.Value, 0);
        if (r is null) return null;

        int mv = (r[0] << 8) | r[1];
        return new BatteryReading(Name, null, ChargeStatus.Unknown, $"{mv} mV");
    }

    // Root feature (índice 0), função 0 = getFeature(featureId) -> índice da feature
    private static byte? GetFeatureIndex(HidStream s, byte dev, ushort featureId)
    {
        var r = Request(s, dev, 0x00, 0, (byte)(featureId >> 8), (byte)featureId);
        return r?[0];
    }

    private static byte[]? Request(HidStream s, byte dev, byte feature, byte function, params byte[] args)
    {
        var tx = new byte[20];
        tx[0] = ReportLong;
        tx[1] = dev;
        tx[2] = feature;
        // swId diferente a cada pedido (1..15): respostas atrasadas de um pedido
        // anterior não são confundidas com a resposta do pedido atual.
        _swId = (byte)(_swId % 15 + 1);
        tx[3] = (byte)((function << 4) | _swId);
        args.CopyTo(tx, 4);

        try { s.Write(tx); } catch { return null; }

        var rx = new byte[20];
        var deadline = DateTime.UtcNow.AddMilliseconds(2500);
        while (DateTime.UtcNow < deadline)
        {
            int n;
            try { n = s.Read(rx, 0, rx.Length); }
            catch (TimeoutException) { continue; } // mouse acordando: espera até o prazo
            catch (IOException) { return null; }

            if (Debug) Console.WriteLine($"  tx {Convert.ToHexString(tx, 0, 7)}  rx {Convert.ToHexString(rx, 0, Math.Min(n, 10))}");
            if (n < 7 || rx[1] != dev) continue;

            // Erro HID++ 2.0: [0x11, dev, 0xFF, feature, func|sw, code]
            if (rx[2] == 0xFF && rx[3] == feature && rx[4] == tx[3]) return null;
            // Erro HID++ 1.0 (ex.: dispositivo desconectado)
            if (rx[2] == 0x8F) return null;

            if (rx[2] == feature && rx[3] == tx[3]) return rx[4..n];
        }
        return null;
    }
}
