using System.Runtime.InteropServices;

namespace Battray.Providers;

/// <summary>
/// Lê a bateria de fones e headsets Bluetooth de qualquer marca, a partir do que o
/// próprio Windows guarda (a mesma porcentagem de Configurações &gt; Bluetooth).
///
/// O Windows grava a bateria na propriedade {104EA319-...} 2 de um dos nós BTHENUM do
/// aparelho (em geral o do perfil Hands-Free). Esse valor continua guardado com o
/// aparelho desligado, por isso a conexão é conferida de outro jeito: com o fone
/// conectado existe uma saída de áudio (classe AudioEndpoint) no mesmo "contêiner"
/// de dispositivo. Com vários fones conectados, vale o primeiro encontrado.
/// </summary>
public sealed class BluetoothBatteryProvider : IBatteryProvider
{
    private static readonly bool Debug = Environment.GetEnvironmentVariable("BATTRAY_DEBUG") == "1";

    public string Name => "Fone";

    public BatteryReading? ReadBattery()
    {
        var audio = Devices(AudioEndpointClass, null)
            .Where(d => d.Container is not null)
            .Select(d => d.Container!.Value)
            .ToHashSet();
        var bluetooth = Devices(null, "BTHENUM");

        foreach (var group in bluetooth.Where(d => d.Container is not null).GroupBy(d => d.Container!.Value))
        {
            bool connected = audio.Contains(group.Key);
            byte? battery = group.Select(d => d.Battery).FirstOrDefault(b => b is not null);
            // O nó principal tem o nome do aparelho; os outros acrescentam o perfil
            // ("... Hands-Free AG", "... Avrcp Transport"). O menor nome é o do aparelho.
            string? name = group.Select(d => d.Name).Where(n => !string.IsNullOrWhiteSpace(n)).MinBy(n => n!.Length);

            if (Debug) Console.WriteLine($"  bt '{name}' bateria={battery} saída de áudio={connected}");
            if (!connected || battery is not byte pct || name is null) continue;
            // O Windows guarda só a porcentagem: não informa se o fone está carregando.
            return new BatteryReading(name, Math.Min((int)pct, 100), ChargeStatus.Unknown, "Bluetooth");
        }
        return null;
    }

    private record struct DeviceInfo(string? Name, Guid? Container, byte? Battery);

    private static List<DeviceInfo> Devices(Guid? cls, string? enumerator)
    {
        var list = new List<DeviceInfo>();
        uint flags = DigcfPresent | (cls is null ? DigcfAllClasses : 0);
        var g = cls ?? Guid.Empty;
        var set = cls is null
            ? SetupDiGetClassDevsW(IntPtr.Zero, enumerator, IntPtr.Zero, flags)
            : SetupDiGetClassDevsW(ref g, enumerator, IntPtr.Zero, flags);
        if (set == IntPtr.Zero || set == new IntPtr(-1)) return list;

        try
        {
            var info = new SpDevinfoData { cbSize = (uint)Marshal.SizeOf<SpDevinfoData>() };
            for (uint i = 0; SetupDiEnumDeviceInfo(set, i, ref info); i++)
            {
                var name = GetProperty(set, ref info, KeyFriendlyName);
                var container = GetProperty(set, ref info, KeyContainerId);
                var battery = GetProperty(set, ref info, KeyBattery);
                list.Add(new DeviceInfo(
                    name is { Length: > 2 } ? System.Text.Encoding.Unicode.GetString(name).TrimEnd('\0') : null,
                    container is { Length: 16 } ? new Guid(container) : null,
                    battery is { Length: 1 } ? battery[0] : null));
            }
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
        return list;
    }

    private static byte[]? GetProperty(IntPtr set, ref SpDevinfoData info, DevPropKey key)
    {
        var buf = new byte[512];
        return SetupDiGetDevicePropertyW(set, ref info, ref key, out _, buf, (uint)buf.Length, out uint size, 0)
            ? buf[..(int)size]
            : null;
    }

    private static readonly Guid AudioEndpointClass = new("c166523c-fe0c-4a94-a586-f1a80cfbbf3e");
    private static readonly DevPropKey KeyFriendlyName = new(new("a45c254e-df1c-4efd-8020-67d146a850e0"), 14);
    private static readonly DevPropKey KeyContainerId = new(new("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c"), 2);
    private static readonly DevPropKey KeyBattery = new(new("104ea319-6ee2-4701-bd47-8ddbf425bbe5"), 2);

    private const uint DigcfPresent = 0x2;
    private const uint DigcfAllClasses = 0x4;

    [StructLayout(LayoutKind.Sequential)]
    private struct DevPropKey(Guid fmtid, uint pid)
    {
        public Guid Fmtid = fmtid;
        public uint Pid = pid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SpDevinfoData
    {
        public uint cbSize;
        public Guid ClassGuid;
        public uint DevInst;
        public IntPtr Reserved;
    }

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SetupDiGetClassDevsW(IntPtr classGuid, string? enumerator, IntPtr parent, uint flags);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SetupDiGetClassDevsW(ref Guid classGuid, string? enumerator, IntPtr parent, uint flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiEnumDeviceInfo(IntPtr set, uint index, ref SpDevinfoData info);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiGetDevicePropertyW(IntPtr set, ref SpDevinfoData info, ref DevPropKey key,
        out uint type, byte[] buffer, uint size, out uint required, uint flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
}
