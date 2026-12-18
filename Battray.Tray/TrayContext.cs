using Battray.Providers;
using Battray.Redragon;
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
    // primeira linha mais longa ("K524: 100% carga completa") dá 121.
    private const string Legend =
        "Verde: 70 a 100%\n" +
        "Amarelo: 30 a 69%\n" +
        "Vermelho: abaixo de 30%\n" +
        "Azul: carregando\n" +
        "Cinza: sem leitura";

    private readonly List<(IBatteryProvider Provider, DeviceKind Kind, NotifyIcon Icon, NotifyIcon Num)> _items = [];
    private readonly ToolStripMenuItem _lastRead = new("Última leitura: --") { Enabled = false };
    private readonly System.Windows.Forms.Timer _timer;
    private readonly System.Windows.Forms.Timer _retryTimer;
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
        var widget = new ToolStripMenuItem("Barrinha ao lado do relógio") { Checked = Settings.ShowWidget, CheckOnClick = true };
        widget.CheckedChanged += (_, _) => { Settings.ShowWidget = widget.Checked; ApplyMode(); };
        menu.Items.Add(widget);
        var number = new ToolStripMenuItem("Ícones: mostrar a % ao lado") { Checked = Settings.ShowNumber, CheckOnClick = true };
        number.CheckedChanged += (_, _) => { Settings.ShowNumber = number.Checked; ApplyMode(); };
        menu.Items.Add(number);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Sair", null, (_, _) => ExitThread());

        // Ordem de criação = ordem na bandeja: desenho do mouse, % do mouse, desenho do teclado, % do teclado.
        (IBatteryProvider, DeviceKind)[] devices =
        [
            (new RedragonProvider(Battray.Redragon.DeviceType.Mouse, "Neva"), DeviceKind.Mouse),
            // O K524RGB-PRO não informa a bateria pelo receptor 2.4G; no modo Bluetooth o Windows
            // recebe o nível ("BT5.0 Keyboard"), e é de lá que ele é lido.
            (new BluetoothBatteryProvider("K524", "BT5.0 Keyboard"), DeviceKind.Keyboard),
        ];
        foreach (var (p, kind) in devices)
        {
            NotifyIcon Make(Icon img, bool visible)
            {
                var n = new NotifyIcon
                {
                    Icon = img,
                    Text = $"{p.Name}: lendo…\n{Legend}",
                    ContextMenuStrip = menu,
                    Visible = visible,
                };
                n.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) RefreshNow(); };
                return n;
            }
            var icon = Make(DeviceIcons.Render(null, kind, Style), false);
            var num = Make(IconRenderer.Render(null, IconStyle.Pixel), false);
            _items.Add((p, kind, icon, num));
        }

        // Barrinha própria ao lado do relógio (padrão). Com ela ligada, os ícones da bandeja somem.
        _widget = new TaskbarWidget(WidgetItems, menu, RefreshNow);
        ApplyMode();

        // Bluetooth: perguntar ao Windows é instantâneo, então olha a cada 10 s quem conectou ou saiu.
        _btTimer = new System.Windows.Forms.Timer { Interval = 10_000 };
        _btTimer.Tick += (_, _) => RefreshBluetooth();
        _btTimer.Start();
        RefreshBluetooth();

        _timer = new System.Windows.Forms.Timer { Interval = (int)Interval.TotalMilliseconds };
        _timer.Tick += (_, _) => RefreshAll();
        _timer.Start();

        _retryTimer = new System.Windows.Forms.Timer { Interval = (int)RetryInterval.TotalMilliseconds };
        _retryTimer.Tick += (_, _) => RefreshAll(onlyMissing: true);

        // Ao mudar a escala (DPI) o tamanho do ícone muda: redesenha.
        SystemEvents.DisplaySettingsChanged += OnDisplayChanged;

        RefreshAll();
    }

    /// <summary>Pedido do usuário: lê tudo e volta a ter direito às tentativas rápidas.</summary>
    private void RefreshNow()
    {
        Scanner.Invalidate();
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
                .Select(i => RefreshOne(i.Provider, i.Kind, i.Icon, i.Num)));
            _lastRead.Text = $"Última leitura: {DateTime.Now:HH:mm}";
            if (_widget.Visible) _widget.Relayout();
        }
        finally { _busy = false; }

        if (_missing.Count == 0) _retriesLeft = MaxRetries;
        else if (_retriesLeft-- > 0) _retryTimer.Start();
    }

    private readonly Dictionary<NotifyIcon, BatteryReading?> _last = [];
    private readonly TaskbarWidget _widget;
    private readonly System.Windows.Forms.Timer _btTimer;
    private List<BluetoothBatteryProvider.BtDevice> _bt = [];
    private List<BatteryReading> _pads = [];
    private bool _btBusy;

    private async void RefreshBluetooth()
    {
        if (_btBusy) return;
        _btBusy = true;
        try
        {
            var (list, pads) = await Task.Run(() =>
            {
                List<BluetoothBatteryProvider.BtDevice> bt;
                try { bt = BluetoothBatteryProvider.Enumerate().Where(d => d.Connected).OrderBy(d => d.Name).ToList(); }
                catch { bt = []; }
                // Controles estilo DualShock 4: o Windows não mostra a bateria, então lemos do próprio controle.
                List<BatteryReading> ds4;
                try { ds4 = Ds4BatteryReader.ReadAll(); }
                catch { ds4 = []; }
                return (bt, ds4);
            });
            bool changed = !list.Select(d => (d.Name, d.Percent)).SequenceEqual(_bt.Select(d => (d.Name, d.Percent))) ||
                           !pads.Select(p => (p.DeviceName, p.Percent, p.Status)).SequenceEqual(_pads.Select(p => (p.DeviceName, p.Percent, p.Status)));
            _bt = list;
            _pads = pads;
            if (changed && _widget.Visible) _widget.Relayout();
        }
        finally { _btBusy = false; }
    }

    /// <summary>
    /// O que a barrinha mostra: o mouse do receptor 2.4G (se respondeu) e todo aparelho Bluetooth
    /// conectado que informa bateria (teclado, fone, controle...). Desconectou, some.
    /// </summary>
    private List<(string Name, DeviceKind Kind, BatteryReading? Reading)> WidgetItems()
    {
        var list = new List<(string, DeviceKind, BatteryReading?)>();
        foreach (var i in _items.Where(i => i.Provider is RedragonProvider))
            if (_last.GetValueOrDefault(i.Icon) is { } r) list.Add((i.Provider.Name, i.Kind, r));
        foreach (var d in _bt)
            list.Add((d.Name, KindOf(d.Kind), new BatteryReading(d.Name, d.Percent, ChargeStatus.Discharging, "Bluetooth")));
        foreach (var p in _pads)
            list.Add((p.DeviceName, DeviceKind.Gamepad, p));
        return list;
    }

    private static DeviceKind KindOf(BtKind k) => k switch
    {
        BtKind.Keyboard => DeviceKind.Keyboard,
        BtKind.Mouse => DeviceKind.Mouse,
        BtKind.Headset => DeviceKind.Headset,
        BtKind.Gamepad => DeviceKind.Gamepad,
        _ => DeviceKind.Other,
    };

    private void ApplyMode()
    {
        bool w = Settings.ShowWidget;
        foreach (var i in _items)
        {
            i.Icon.Visible = !w;
            i.Num.Visible = !w && Settings.ShowNumber;
        }
        if (w) { _widget.Show(); _widget.Relayout(); }
        else _widget.Hide();
    }

    private void RedrawAll()
    {
        foreach (var (p, kind, icon, num) in _items)
            Show(icon, num, p, kind, _last.GetValueOrDefault(icon));
    }

    private async Task RefreshOne(IBatteryProvider provider, DeviceKind kind, NotifyIcon icon, NotifyIcon num)
    {
        // A leitura HID pode levar alguns segundos: fora da thread da UI.
        BatteryReading? r;
        try { r = await Task.Run(provider.ReadBattery); }
        catch { r = null; }

        _last[icon] = r;
        if (r is null) _missing.Add(icon);
        else _missing.Remove(icon);
        Show(icon, num, provider, kind, r);
    }

    // Dois ícones por dispositivo: o desenho (mouse/teclado) e, ao lado, a % em número
    // na mesma cor (100% aparece como ✓, porque três dígitos não cabem em 16 px).
    private static void Show(NotifyIcon icon, NotifyIcon num, IBatteryProvider provider, DeviceKind kind, BatteryReading? r)
    {
        var old = icon.Icon;
        icon.Icon = DeviceIcons.Render(r, kind, Style);
        old?.Dispose();
        old = num.Icon;
        num.Icon = IconRenderer.Render(r, IconStyle.Pixel);
        old?.Dispose();

        string line = r switch
        {
            null => "sem resposta",
            { Percent: int p, Detail: "dormindo, última leitura" } => $"{p}% (dormindo)",
            { Percent: int p } => $"{p}% {StatusText(r.Status)}",
            _ => r.Detail ?? "sem leitura",
        };
        string tip = $"{provider.Name}: {line}\n{Legend}";
        icon.Text = num.Text = tip.Length > 127 ? tip[..127] : tip;
    }

    private static string StatusText(ChargeStatus s) => s switch
    {
        ChargeStatus.Discharging => "descarregando",
        ChargeStatus.Charging => "carregando",
        ChargeStatus.Full => "carga completa",
        ChargeStatus.Error => "erro de carga",
        _ => "",
    };

    private void OnDisplayChanged(object? sender, EventArgs e) => RedrawAll();

    protected override void ExitThreadCore()
    {
        SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
        _timer.Stop();
        _retryTimer.Stop();
        _btTimer.Stop();
        _widget.Close();
        foreach (var icon in _items.SelectMany(i => new[] { i.Icon, i.Num }))
        {
            icon.Visible = false; // remove da bandeja na hora, sem "ícone fantasma"
            icon.Icon?.Dispose();
            icon.Dispose();
        }
        base.ExitThreadCore();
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

/// <summary>Preferências guardadas em HKCU\Software\Battray.</summary>
internal static class Settings
{
    private const string Key = @"Software\Battray";

    public static bool ShowWidget
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(Key);
            return k?.GetValue("Barrinha") is not int v || v != 0; // padrão: ligada
        }
        set
        {
            using var k = Registry.CurrentUser.CreateSubKey(Key);
            k.SetValue("Barrinha", value ? 1 : 0, RegistryValueKind.DWord);
        }
    }

    /// <summary>Distância da barrinha até a borda direita da barra de tarefas, se o usuário arrastou.</summary>
    public static int? WidgetRightOffset
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(Key);
            return k?.GetValue("BarrinhaDireita") is int v ? v : null;
        }
        set
        {
            using var k = Registry.CurrentUser.CreateSubKey(Key);
            if (value is int v) k.SetValue("BarrinhaDireita", v, RegistryValueKind.DWord);
            else k.DeleteValue("BarrinhaDireita", false);
        }
    }

    public static bool ShowNumber
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(Key);
            return k?.GetValue("MostrarNumero") is not int v || v != 0; // padrão: ligado
        }
        set
        {
            using var k = Registry.CurrentUser.CreateSubKey(Key);
            k.SetValue("MostrarNumero", value ? 1 : 0, RegistryValueKind.DWord);
        }
    }
}
