using HidSharp;

namespace Battray.Providers;

/// <summary>
/// Lê a bateria de dispositivos Logitech via HID++ 2.0, pelo receptor
/// (LIGHTSPEED, Unifying ou Bolt), pelo cabo USB ou por Bluetooth.
/// Testado com o PRO X Superlight 2 (receptor 046D:C547).
/// </summary>
public sealed class LogitechProvider : IBatteryProvider
{
    private const int LogitechVid = 0x046D;
    private const byte ReportLong = 0x11;  // HID++ long report (20 bytes)
    private static byte _swId;             // software id (identifica nossas requisições nas respostas)

    private const ushort FeatureDeviceNameType = 0x0005;
    private const ushort FeatureUnifiedBattery = 0x1004;
    private const ushort FeatureBatteryStatus = 0x1000;
    private const ushort FeatureBatteryVoltage = 0x1001;

    /// <summary>Tipos devolvidos por getDeviceType (feature 0x0005).</summary>
    public enum DeviceType : byte { Keyboard = 0, RemoteControl = 1, Numpad = 2, Mouse = 3, Touchpad = 4, Trackball = 5, Presenter = 6, Receiver = 7 }

    private static readonly bool Debug = Environment.GetEnvironmentVariable("BATTRAY_DEBUG") == "1";

    private readonly int[] _directPids;
    private readonly int[] _receiverPids;
    private readonly bool _anyBluetooth;
    private readonly DeviceType? _type;

    /// <param name="name">Nome mostrado na bandeja.</param>
    /// <param name="directPids">PIDs do dispositivo ligado diretamente (cabo ou Bluetooth); índice HID++ 0xFF.</param>
    /// <param name="receiverPids">PIDs dos receptores em que o dispositivo pode estar pareado (índices 1 a 6).</param>
    /// <param name="type">Se indicado, ignora dispositivos de outro tipo (útil com vários aparelhos no mesmo receptor).</param>
    /// <param name="anyBluetooth">Também procura qualquer dispositivo Logitech Bluetooth (PID 0xBxxx) do tipo indicado.</param>
    public LogitechProvider(string name, int[] directPids, int[] receiverPids, DeviceType? type = null, bool anyBluetooth = false)
    {
        Name = name;
        _directPids = directPids;
        _receiverPids = receiverPids;
        _type = type;
        _anyBluetooth = anyBluetooth;
    }

    /// <summary>PRO X Superlight 2: receptor LIGHTSPEED (C547) ou cabo (C094).</summary>
    public static LogitechProvider Superlight2() => new("Superlight 2", [0xC094], [0xC547]);

    /// <summary>
    /// MX Keys: receptor Unifying (C52B/C532), receptor Bolt (C548) ou Bluetooth (B35B e outros 0xBxxx).
    /// O layout (ex.: PT-PT) não muda nada na leitura da bateria.
    /// </summary>
    public static LogitechProvider MxKeys() =>
        new("MX Keys", [0xB35B], [0xC52B, 0xC532, 0xC548], DeviceType.Keyboard, anyBluetooth: true);

    public string Name { get; }

    public BatteryReading? ReadBattery()
    {
        // 1) Ligação direta (cabo ou Bluetooth): o dispositivo é um HID próprio. Índice HID++ 0xFF.
        foreach (var hid in DirectDevices())
        {
            var direct = Read(hid, [0xFF]);
            if (direct is not null) return direct;
        }

        // 2) Receptor: dispositivo pareado num dos índices 1 a 6.
        foreach (var pid in _receiverPids)
        {
            var hid = LongReportDevice(DeviceList.Local.GetHidDevices(LogitechVid, pid));
            var r = hid is null ? null : Read(hid, [1, 2, 3, 4, 5, 6]);
            if (r is not null) return r;
        }
        return null;
    }

    private IEnumerable<HidDevice> DirectDevices()
    {
        var all = DeviceList.Local.GetHidDevices(LogitechVid).ToList();
        var pids = _directPids.AsEnumerable();
        if (_anyBluetooth)
            pids = pids.Concat(all.Select(d => d.ProductID).Where(p => (p & 0xF000) == 0xB000));
        foreach (var pid in pids.Distinct())
        {
            var hid = LongReportDevice(all.Where(d => d.ProductID == pid));
            if (hid is not null) yield return hid;
        }
    }

    private static HidDevice? LongReportDevice(IEnumerable<HidDevice> devices) =>
        devices.FirstOrDefault(d => { try { return d.GetMaxOutputReportLength() == 20; } catch { return false; } });

    private BatteryReading? Read(HidDevice hid, byte[] deviceIndexes)
    {
        HidStream stream;
        try { stream = hid.Open(); } catch { return null; }

        using (stream)
        {
            stream.ReadTimeout = 500;
            var giveUp = DateTime.UtcNow.AddSeconds(6); // teto total de espera

            foreach (var dev in deviceIndexes)
            {
                // Outro aparelho no mesmo receptor (ex.: um mouse Logitech junto do MX Keys): pula.
                if (_type is not null && GetDeviceType(stream, dev) is DeviceType t && t != _type) continue;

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

    private static DeviceType? GetDeviceType(HidStream s, byte dev)
    {
        var idx = GetFeatureIndex(s, dev, FeatureDeviceNameType);
        if (idx is not > 0) return null;
        var r = Request(s, dev, idx.Value, 2); // getDeviceType
        return r is null ? null : (DeviceType)r[0];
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
