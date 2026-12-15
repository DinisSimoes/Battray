using System.Runtime.InteropServices;
using HidSharp;
using Microsoft.Win32.SafeHandles;

namespace Battray.Providers;

/// <summary>
/// Lê a bateria do Razer DeathAdder V2 Pro, sem o Synapse.
///
/// Protocolo (o mesmo que o projeto OpenRazer usa): relatório de feature de 90 bytes
/// (+ 1 byte de report id = 0 no Windows):
///   [0] status        0x00 no pedido; na resposta 0x02 = ok, 0x01 = ocupado,
///                     0x03 = falha, 0x04 = sem resposta do mouse, 0x05 = não suportado
///   [1] transaction id (0x3F no DeathAdder V2 Pro)
///   [2..3] pacotes restantes, [4] tipo de protocolo
///   [5] tamanho dos dados, [6] classe do comando, [7] id do comando
///   [8..87] argumentos, [88] CRC = XOR dos bytes 2..87, [89] reservado
///
///   bateria:     classe 0x07, comando 0x80 → argumento[1] = 0..255
///   carregando:  classe 0x07, comando 0x84 → argumento[1] = 1 se carregando
///
/// O Windows abre mouses em modo exclusivo, por isso o handle é aberto sem direitos
/// de leitura/escrita (acesso 0), que basta para enviar e ler relatórios de feature.
/// </summary>
public sealed class RazerProvider : IBatteryProvider
{
    private const int RazerVid = 0x1532;
    private const int WiredPid = 0x007C;     // DeathAdder V2 Pro no cabo USB
    private const int WirelessPid = 0x007D;  // DeathAdder V2 Pro pelo dongle HyperSpeed

    private const int ReportLength = 91;     // 1 (report id) + 90
    private static readonly byte[] TransactionIds = [0x3F, 0x1F, 0xFF];

    private const byte ClassPower = 0x07;
    private const byte CmdBatteryLevel = 0x80;
    private const byte CmdChargingStatus = 0x84;

    private const byte StatusBusy = 0x01;
    private const byte StatusOk = 0x02;

    private static readonly bool Debug = Environment.GetEnvironmentVariable("BATTRAY_DEBUG") == "1";

    public string Name => "DeathAdder"; // curto: a dica do Windows tem no máximo 127 caracteres

    public BatteryReading? ReadBattery()
    {
        // Cabo primeiro: ligado ao cabo, o mouse vira um dispositivo USB próprio.
        return Read(WiredPid) ?? Read(WirelessPid);
    }

    private BatteryReading? Read(int pid)
    {
        // O mouse expõe várias coleções HID; só uma aceita os comandos. Tenta cada uma.
        foreach (var dev in DeviceList.Local.GetHidDevices(RazerVid, pid))
        {
            using var h = Open(dev.DevicePath);
            if (h.IsInvalid) continue;

            foreach (var tid in TransactionIds)
            {
                var level = Request(h, tid, ClassPower, CmdBatteryLevel);
                if (level is null) continue;

                int pct = (int)Math.Round(level[1] * 100 / 255.0);
                var charging = Request(h, tid, ClassPower, CmdChargingStatus);
                var status = charging is not null && charging[1] == 1
                    ? (pct >= 100 ? ChargeStatus.Full : ChargeStatus.Charging)
                    : ChargeStatus.Discharging;
                return new BatteryReading(Name, pct, status, pid == WiredPid ? "cabo" : "sem fio");
            }
        }
        return null;
    }

    /// <summary>Envia um comando e devolve os argumentos da resposta (80 bytes), ou null.</summary>
    private static byte[]? Request(SafeFileHandle h, byte tid, byte cmdClass, byte cmdId)
    {
        var tx = new byte[ReportLength];
        tx[2] = tid;
        tx[6] = 0x02;      // tamanho dos dados
        tx[7] = cmdClass;
        tx[8] = cmdId;
        tx[89] = Crc(tx);

        if (!HidD_SetFeature(h, tx, tx.Length)) return null;

        var rx = new byte[ReportLength];
        for (int attempt = 0; attempt < 15; attempt++)
        {
            Thread.Sleep(attempt == 0 ? 20 : 50); // o dongle precisa de tempo para falar com o mouse
            Array.Clear(rx);
            if (!HidD_GetFeature(h, rx, rx.Length)) return null;

            if (Debug) Console.WriteLine($"  razer tx {Convert.ToHexString(tx, 1, 9)}  rx {Convert.ToHexString(rx, 1, 12)}");

            byte status = rx[1];
            if (status == StatusBusy) continue;
            if (status != StatusOk) return null;
            if (rx[2] != tid || rx[7] != cmdClass || rx[8] != cmdId) continue;
            return rx[9..89];
        }
        return null;
    }

    // XOR dos bytes 2..87 do relatório (no buffer há 1 byte de report id antes).
    private static byte Crc(byte[] buf)
    {
        byte crc = 0;
        for (int i = 3; i < 89; i++) crc ^= buf[i];
        return crc;
    }

    private static SafeFileHandle Open(string path) =>
        CreateFile(path, 0, FileShareReadWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);

    private const uint FileShareReadWrite = 0x1 | 0x2;
    private const uint OpenExisting = 3;

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern SafeFileHandle CreateFile(string fileName, uint access, uint share,
        IntPtr security, uint creation, uint flags, IntPtr template);

    [DllImport("hid.dll", SetLastError = true)]
    private static extern bool HidD_SetFeature(SafeFileHandle device, byte[] buffer, int length);

    [DllImport("hid.dll", SetLastError = true)]
    private static extern bool HidD_GetFeature(SafeFileHandle device, byte[] buffer, int length);
}
