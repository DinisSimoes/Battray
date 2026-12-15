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
    // primeira linha mais longa ("Superlight 2: 100% carga completa") dá 127 exatos.
    private const string Legend =
        "Branco: acima de 50%\n" +
        "Amarelo: 21 a 50%\n" +
        "Vermelho: até 20%\n" +
        "Verde: carregando\n" +
        "Cinza: sem leitura";

    private readonly List<(IBatteryProvider Provider, DeviceKind Kind, NotifyIcon Icon)> _items = [];
    private readonly ToolStripMenuItem _lastRead = new("Última leitura: --") { Enabled = false };
    private readonly System.Windows.Forms.Timer _timer;
    private readonly System.Windows.Forms.Timer _retryTimer;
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
        (IBatteryProvider, DeviceKind)[] devices =
        [
            (new LogitechProvider(), DeviceKind.Mouse),
            (new AulaProvider(), DeviceKind.Keyboard),
            // Fone ou headset Bluetooth de qualquer marca; cinza quando nenhum está conectado.
            (new BluetoothBatteryProvider(), DeviceKind.Headphones),
        ];
        foreach (var (p, kind) in devices)
        {
            var icon = new NotifyIcon
            {
                Icon = DeviceIcons.Render(null, kind, Style),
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

        // Dispositivo conectado ou desconectado (USB ou Bluetooth): lê de novo em 3 s,
        // sem esperar os 2 minutos. Vários avisos seguidos contam como um só.
        _deviceChangeTimer = new System.Windows.Forms.Timer { Interval = 3000 };
        _deviceChangeTimer.Tick += (_, _) => { _deviceChangeTimer.Stop(); RefreshNow(); };
        _deviceWatcher = new DeviceChangeWindow(() => { _deviceChangeTimer.Stop(); _deviceChangeTimer.Start(); });

        RefreshAll();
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

    private async Task RefreshOne(IBatteryProvider provider, DeviceKind kind, NotifyIcon icon)
    {
        // A leitura HID pode levar alguns segundos: fora da thread da UI.
        BatteryReading? r;
        try { r = await Task.Run(provider.ReadBattery); }
        catch { r = null; }

        if (r is null) _missing.Add(icon);
        else _missing.Remove(icon);
        Show(icon, provider, kind, r);
    }

    private static void Show(NotifyIcon icon, IBatteryProvider provider, DeviceKind kind, BatteryReading? r)
    {
        var old = icon.Icon;
        icon.Icon = DeviceIcons.Render(r, kind, Style);
        old?.Dispose();

        string line = r switch
        {
            null when kind == DeviceKind.Headphones => "nenhum conectado",
            null => "sem resposta",
            { Percent: int p } => $"{p}% {StatusText(r.Status)}".TrimEnd(),
            _ => r.Detail ?? "sem leitura",
        };
        // O nome vem da leitura: no fone é o nome do aparelho no Windows, que pode ser
        // longo. Encurta o nome para a legenda caber nos 127 caracteres da dica.
        string name = r?.DeviceName ?? provider.Name;
        int room = 127 - $": {line}\n{Legend}".Length;
        if (name.Length > room) name = name[..Math.Max(1, room - 1)] + "…";
        string tip = $"{name}: {line}\n{Legend}";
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
/// Janela invisível que só recebe WM_DEVICECHANGE: o Windows avisa todas as janelas
/// quando um dispositivo USB ou Bluetooth aparece ou some.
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
