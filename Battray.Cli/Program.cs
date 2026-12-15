using Battray.Providers;

// Lista de módulos. Para suportar um novo dispositivo, basta adicionar aqui.
IBatteryProvider[] providers =
[
    new RazerProvider(),
    LogitechProvider.MxKeys(),
    new FirstAvailableProvider("Headset",
        new ArctisProvider(),
        new BluetoothBatteryProvider("UGREEN", "UGREEN HiTune Max5c")),
];

foreach (var provider in providers)
{
    var r = provider.ReadBattery();
    if (r is null)
    {
        Console.WriteLine($"{provider.Name}: não encontrado / sem resposta");
        continue;
    }

    string status = r.Status switch
    {
        ChargeStatus.Discharging => "descarregando",
        ChargeStatus.Charging => "carregando",
        ChargeStatus.Full => "carga completa",
        ChargeStatus.Error => "erro de carga",
        _ => "status desconhecido",
    };
    string value = r.Percent is int p ? $"{p}%" : r.Detail ?? "?";
    Console.WriteLine($"{r.DeviceName}: {value} ({status})");
}
