using Battray.Providers;
using Microsoft.Win32;

namespace Battray.Tray;

/// <summary>
/// Um ícone na bandeja por dispositivo. Atualiza a cada <see cref="Interval"/>,
/// ou na hora ao clicar com o botão esquerdo em qualquer ícone.
/// </summary>
internal sealed class TrayContext : ApplicationContext
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(2);

    // Quem não respondeu (ex.: dongle ainda não pronto logo após o login) é
    // consultado de novo a cada 5 s, por até 12 vezes; depois, só no ritmo normal.
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(5);
    private const int MaxRetries = 12;

    private static readonly GlyphStyle Style = GlyphStyle.Parts; // escolhido: 3 · peças

    // Legenda mostrada na dica. O Windows limita a dica a 127 caracteres: com a
    // primeira linha mais longa ("DeathAdder: 100% carga completa") dá 125.
    private const string Legend =
        "Branco: acima de 50%\n" +
        "Amarelo: 21 a 50%\n" +
        "Vermelho: até 20%\n" +
        "Verde: carregando\n" +
        "Cinza: sem leitura";

    private readonly List<(IBatteryProvider Provider, Func<BatteryReading?, DeviceKind> Kind, NotifyIcon Icon)> _items = [];
    private readonly ToolStripMenuItem _lastRead = new("Última leitura: --") { Enabled = false };
    private readonly System.Windows.Forms.Timer _timer;
    private readonly System.Windows.Forms.Timer _retryTimer;
    private readonly System.Windows.Forms.Timer _pinTimer;
    private readonly System.Windows.Forms.Timer _deviceChangeTimer;
    private readonly DeviceChangeWindow _deviceWatcher;
    private readonly HashSet<NotifyIcon> _missing = []; // sem resposta na última leitura
    private int _retriesLeft = MaxRetries;
    private bool _busy;

    public TrayContext()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add(_lastRead);
        menu.Items.Add("Atualizar agora", null, (_, _) => RefreshNow());
        var autoStart = new ToolStripMenuItem("Iniciar com o Windows") { Checked = AutoStart.IsEnabled, CheckOnClick = true };
        autoStart.CheckedChanged += (_, _) => AutoStart.Set(autoStart.Checked);
        menu.Items.Add(autoStart);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Sair", null, (_, _) => ExitThread());

        // Ordem de criação = ordem na bandeja (mouse à esquerda, teclado à direita).
        // O ícone pode depender da leitura: o do headset muda conforme o aparelho lido.
        var arctis = new ArctisProvider();
        (IBatteryProvider, Func<BatteryReading?, DeviceKind>)[] devices =
        [
            (new RazerProvider(), _ => DeviceKind.Mouse),
            (LogitechProvider.MxKeys(), _ => DeviceKind.Keyboard),
            // Um só ícone para os dois headsets: o Arctis 9 se estiver ligado, senão os
            // UGREEN por Bluetooth. Sem nenhum ligado, o ícone fica cinzento.
            // Ícone com microfone para o Arctis; auscultadores para os UGREEN ou nenhum ligado.
            (new FirstAvailableProvider("Headset",
                arctis,
                new BluetoothBatteryProvider("UGREEN", "UGREEN HiTune Max5c")),
             r => r?.DeviceName == arctis.Name ? DeviceKind.Headset : DeviceKind.Headphones),
        ];
        foreach (var (p, kind) in devices)
        {
            var icon = new NotifyIcon
            {
                Icon = DeviceIcons.Render(null, kind(null), Style),
                Text = $"{p.Name}: lendo…\n{Legend}",
                ContextMenuStrip = menu,
                Visible = true,
            };
            icon.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) RefreshNow(); };
            _items.Add((p, kind, icon));
        }

        _timer = new System.Windows.Forms.Timer { Interval = (int)Interval.TotalMilliseconds };
        _timer.Tick += (_, _) => RefreshAll();
        _timer.Start();

        _retryTimer = new System.Windows.Forms.Timer { Interval = (int)RetryInterval.TotalMilliseconds };
        _retryTimer.Tick += (_, _) => RefreshAll(onlyMissing: true);

        // Ao mudar a escala (DPI) o tamanho do ícone muda: redesenha.
        SystemEvents.DisplaySettingsChanged += OnDisplayChanged;

        // Aparelho ligado ou desligado (USB ou Bluetooth): lê de novo daqui a pouco,
        // sem esperar pelos 2 minutos. Vários avisos seguidos contam como um só.
        _deviceChangeTimer = new System.Windows.Forms.Timer { Interval = 3000 };
        _deviceChangeTimer.Tick += (_, _) => { _deviceChangeTimer.Stop(); RefreshNow(); };
        _deviceWatcher = new DeviceChangeWindow(() => { _deviceChangeTimer.Stop(); _deviceChangeTimer.Start(); });

        RefreshAll();

        // O Windows 11 esconde ícones novos atrás da seta "^". Fixa os nossos na barra,
        // depois de o Explorer registar os ícones (leva alguns segundos).
        var pinTries = 0;
        _pinTimer = new System.Windows.Forms.Timer { Interval = 3000 };
        _pinTimer.Tick += (_, _) =>
        {
            var (done, changed) = TrayPin.PinOwnIcons(_items.Count);
            if (changed)
            {
                // O Explorer só lê IsPromoted quando o ícone é adicionado: recria os ícones.
                foreach (var (_, _, icon) in _items) icon.Visible = false;
                foreach (var (_, _, icon) in _items) icon.Visible = true;
            }
            if (done || ++pinTries >= 10) _pinTimer.Stop();
        };
        _pinTimer.Start();
    }

    /// <summary>Pedido do usuário: lê tudo e volta a ter direito às tentativas rápidas.</summary>
    private void RefreshNow()
    {
        _retriesLeft = MaxRetries;
        RefreshAll();
    }

    private async void RefreshAll(bool onlyMissing = false)
    {
        if (_busy) return;
        _busy = true;
        _retryTimer.Stop();
        try
        {
            // Dispositivos em paralelo: um lento não segura o ícone do outro.
            await Task.WhenAll(_items
                .Where(i => !onlyMissing || _missing.Contains(i.Icon))
                .Select(i => RefreshOne(i.Provider, i.Kind, i.Icon)));
            _lastRead.Text = $"Última leitura: {DateTime.Now:HH:mm}";
        }
        finally { _busy = false; }

        if (_missing.Count == 0) _retriesLeft = MaxRetries;
        else if (_retriesLeft-- > 0) _retryTimer.Start();
    }

    private async Task RefreshOne(IBatteryProvider provider, Func<BatteryReading?, DeviceKind> kind, NotifyIcon icon)
    {
        // A leitura HID pode levar alguns segundos: fora da thread da UI.
        BatteryReading? r;
        try { r = await Task.Run(provider.ReadBattery); }
        catch { r = null; }

        if (r is null) _missing.Add(icon);
        else _missing.Remove(icon);
        Show(icon, provider, kind(r), r);
    }

    private static void Show(NotifyIcon icon, IBatteryProvider provider, DeviceKind kind, BatteryReading? r)
    {
        var old = icon.Icon;
        icon.Icon = DeviceIcons.Render(r, kind, Style);
        old?.Dispose();

        string line = r switch
        {
            null when kind is DeviceKind.Headset or DeviceKind.Headphones => "nenhum ligado",
            null => "sem resposta",
            { Percent: int p } => $"{p}% {StatusText(r.Status)}",
            _ => r.Detail ?? "sem leitura",
        };
        string tip = $"{r?.DeviceName ?? provider.Name}: {line}\n{Legend}";
        icon.Text = tip.Length > 127 ? tip[..127] : tip;
    }

    private static string StatusText(ChargeStatus s) => s switch
    {
        ChargeStatus.Discharging => "descarregando",
        ChargeStatus.Charging => "carregando",
        ChargeStatus.Full => "carga completa",
        ChargeStatus.Error => "erro de carga",
        _ => "",
    };

    private void OnDisplayChanged(object? sender, EventArgs e) => RefreshAll();

    protected override void ExitThreadCore()
    {
        SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
        _timer.Stop();
        _retryTimer.Stop();
        _pinTimer.Stop();
        _deviceChangeTimer.Stop();
        _deviceWatcher.DestroyHandle();
        foreach (var (_, _, icon) in _items)
        {
            icon.Visible = false; // remove da bandeja na hora, sem "ícone fantasma"
            icon.Icon?.Dispose();
            icon.Dispose();
        }
        base.ExitThreadCore();
    }
}

/// <summary>
/// Fixa os ícones do Battray na barra de tarefas (Windows 11 22H2 ou mais recente).
/// O Explorer guarda cada ícone da bandeja em HKCU\Control Panel\NotifyIconSettings,
/// com o caminho do executável; o valor IsPromoted = 1 deixa o ícone sempre visível.
/// Só mexe em entradas sem IsPromoted: se o usuário desafixar um ícone nas
/// configurações, o Windows grava IsPromoted = 0 e essa escolha é respeitada.
/// </summary>
internal static class TrayPin
{
    private const string SettingsKey = @"Control Panel\NotifyIconSettings";

    /// <summary>
    /// Done = já encontrou as entradas de todos os ícones; Changed = fixou algum agora.
    /// </summary>
    public static (bool Done, bool Changed) PinOwnIcons(int iconCount)
    {
        try
        {
            using var root = Registry.CurrentUser.OpenSubKey(SettingsKey);
            if (root is null) return (true, false); // Windows sem esse recurso: nada a fazer

            int found = 0;
            bool changed = false;
            foreach (var name in root.GetSubKeyNames())
            {
                using var k = root.OpenSubKey(name, writable: true);
                if (k?.GetValue("ExecutablePath") is not string path ||
                    !string.Equals(path, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase)) continue;

                found++;
                if (k.GetValue("IsPromoted") is null)
                {
                    k.SetValue("IsPromoted", 1, RegistryValueKind.DWord);
                    changed = true;
                }
            }
            return (found >= iconCount, changed);
        }
        catch { return (true, false); }
    }
}

/// <summary>
/// Janela invisível que só serve para receber WM_DEVICECHANGE: o Windows avisa
/// todas as janelas quando um aparelho USB ou Bluetooth aparece ou desaparece.
/// </summary>
internal sealed class DeviceChangeWindow : NativeWindow
{
    private const int WmDeviceChange = 0x0219;
    private readonly Action _onChange;

    public DeviceChangeWindow(Action onChange)
    {
        _onChange = onChange;
        CreateHandle(new CreateParams());
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmDeviceChange) _onChange();
        base.WndProc(ref m);
    }
}

/// <summary>Liga/desliga a inicialização com o Windows (HKCU\...\Run).</summary>
internal static class AutoStart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Battray";

    public static bool IsEnabled
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey);
            return k?.GetValue(ValueName) is string;
        }
    }

    public static void Set(bool enabled)
    {
        using var k = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled) k.SetValue(ValueName, $"\"{Environment.ProcessPath}\"");
        else k.DeleteValue(ValueName, throwOnMissingValue: false);
    }
}
