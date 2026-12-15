namespace Battray.Providers;

/// <summary>
/// Junta vários aparelhos num só ícone: devolve a leitura do primeiro que responder,
/// pela ordem dada. Ex.: headset = Arctis 9 se estiver ligado, senão os fones Bluetooth.
/// </summary>
public sealed class FirstAvailableProvider(string name, params IBatteryProvider[] providers) : IBatteryProvider
{
    public string Name { get; } = name;

    public BatteryReading? ReadBattery()
    {
        foreach (var p in providers)
        {
            BatteryReading? r;
            try { r = p.ReadBattery(); } catch { r = null; }
            if (r is not null) return r;
        }
        return null;
    }
}
