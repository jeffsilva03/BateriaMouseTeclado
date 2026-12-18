using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using Battray.Providers;
using Microsoft.Win32;

namespace Battray.Tray;

/// <summary>
/// Barrinha encostada na barra de tarefas, ao lado do relógio: desenho do aparelho + porcentagem,
/// em tamanho legível e na cor do nível. Não tem borda nem fundo próprio (o fundo é uma cor-chave
/// transparente, parecida com a da barra de tarefas para que a borda suavizada do texto não apareça).
///
/// - arrastar com o botão esquerdo: muda de lugar (fica salvo);
/// - clique simples: lê a bateria na hora;
/// - botão direito: o mesmo menu dos ícones.
/// </summary>
internal sealed class TaskbarWidget : Form
{
    // Lista viva: muda quando um fone ou controle Bluetooth conecta ou desconecta.
    private readonly Func<List<(string Name, DeviceKind Kind, BatteryReading? Reading)>> _devices;
    private readonly Action _refresh;
    private readonly System.Windows.Forms.Timer _keepOnTop;
    private readonly ToolTip _tip = new();
    private Point _dragStart;
    private bool _dragging, _moved;

    public TaskbarWidget(Func<List<(string Name, DeviceKind Kind, BatteryReading? Reading)>> devices, ContextMenuStrip menu, Action refresh)
    {
        _devices = devices;
        _refresh = refresh;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        DoubleBuffered = true;
        ContextMenuStrip = menu;
        ApplyTheme();

        // A barra de tarefas também é "sempre no topo": ao clicar nela, ela passa na frente.
        // Reafirma a posição a cada segundo e some quando há um app em tela cheia.
        _keepOnTop = new System.Windows.Forms.Timer { Interval = 1000 };
        _keepOnTop.Tick += (_, _) => KeepOnTop();
        _keepOnTop.Start();

        SystemEvents.UserPreferenceChanged += OnPrefsChanged;
        SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
    }

    // Janela de ferramenta (não aparece no Alt+Tab) que não rouba o foco ao clicar.
    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x80 /*WS_EX_TOOLWINDOW*/ | 0x08000000 /*WS_EX_NOACTIVATE*/;
            return cp;
        }
    }

    protected override bool ShowWithoutActivation => true;

    private bool _light;

    private void ApplyTheme()
    {
        using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        _light = k?.GetValue("SystemUsesLightTheme") is int v && v == 1;
        // Cor-chave próxima da barra de tarefas do Windows 11 (escura ou clara).
        var key = _light ? Color.FromArgb(238, 238, 239) : Color.FromArgb(29, 29, 31);
        BackColor = key;
        TransparencyKey = key;
    }

    private void OnPrefsChanged(object? s, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color) { ApplyTheme(); Invalidate(); }
    }

    private void OnDisplayChanged(object? s, EventArgs e) => Relayout();

    private int Scale => Math.Max(1, (int)Math.Round(DeviceDpi / 96.0));

    /// <summary>Redesenha com os valores atuais e reposiciona.</summary>
    public void Relayout()
    {
        int s = Scale;
        using var g = CreateGraphics();
        using var font = MakeFont();
        int w = 6 * s;
        foreach (var d in Items())
            w += 16 * s + 4 * s + (int)Math.Ceiling(g.MeasureString(Text(d.Reading), font, PointF.Empty, StringFormat.GenericTypographic).Width) + 12 * s;
        var bar = Taskbar.Rect();
        Size = new Size(w, Math.Max(24 * s, Math.Min(bar.Height, 40 * s)));
        Location = DefaultLocation(bar);
        UpdateTip();
        Invalidate();
    }

    private Font MakeFont() => new("Segoe UI Semibold", 14f * DeviceDpi / 96f, FontStyle.Regular, GraphicsUnit.Pixel);

    // Sem nada conectado, mostra uma pilha cinza para a barrinha não sumir de vez.
    private List<(string Name, DeviceKind Kind, BatteryReading? Reading)> Items()
    {
        var list = _devices();
        return list.Count > 0 ? list : [("Nenhum aparelho conectado", DeviceKind.Other, null)];
    }

    private static string Text(BatteryReading? r) => r?.Percent is int p ? $"{p}%" : "--";

    private Point DefaultLocation(Rectangle bar)
    {
        int y = bar.Top + (bar.Height - Height) / 2;
        int? saved = Settings.WidgetRightOffset;
        if (saved is int off) return new Point(Math.Clamp(bar.Right - off - Width, bar.Left, bar.Right - Width), y);
        // Padrão: logo à esquerda da área de notificação (setinha, Wi-Fi, som, relógio).
        int trayLeft = Taskbar.TrayLeft() ?? bar.Right - 260 * Scale;
        return new Point(trayLeft - Width - 4 * Scale, y);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        int s = Scale;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; // sem ClearType: a cor-chave não deixa franja colorida
        using var font = MakeFont();
        float x = 6 * s;
        foreach (var d in Items())
        {
            var r = d.Reading;
            var color = DeviceIcons.StateColor(r);
            using (var icon = DeviceIcons.RenderBitmap(r, d.Kind, GlyphStyle.Parts, 16 * s))
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.DrawImage(icon, x, (Height - 16 * s) / 2f, 16 * s, 16 * s);
            }
            x += 16 * s + 4 * s;
            string t = Text(r);
            var size = g.MeasureString(t, font, PointF.Empty, StringFormat.GenericTypographic);
            using var brush = new SolidBrush(color);
            g.DrawString(t, font, brush, x, (Height - size.Height) / 2f, StringFormat.GenericTypographic);
            x += size.Width + 12 * s;
        }
    }

    private void UpdateTip()
    {
        var lines = Items().Select(d =>
        {
            var r = d.Reading;
            return $"{d.Name}: {(r?.Percent is int p ? $"{p}%" : "sem leitura")}";
        });
        _tip.SetToolTip(this, string.Join("\n", lines) + "\nClique: atualizar · arraste: mover");
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        _dragging = true;
        _moved = false;
        _dragStart = e.Location;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (!_dragging) return;
        int dx = e.X - _dragStart.X;
        if (!_moved && Math.Abs(dx) < 4) return;
        _moved = true;
        var bar = Taskbar.Rect();
        Left = Math.Clamp(Left + dx, bar.Left, bar.Right - Width);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        _dragging = false;
        if (_moved) Settings.WidgetRightOffset = Taskbar.Rect().Right - Right;
        else _refresh();
    }

    private void KeepOnTop()
    {
        if (!Visible) return;
        if (Taskbar.ForegroundIsFullscreen())
        {
            if (Opacity > 0) Opacity = 0;
            return;
        }
        if (Opacity < 1) Opacity = 1;
        SetWindowPos(Handle, new IntPtr(-1) /*HWND_TOPMOST*/, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010 /*NOSIZE|NOMOVE|NOACTIVATE*/);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            SystemEvents.UserPreferenceChanged -= OnPrefsChanged;
            SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
            _keepOnTop.Dispose();
            _tip.Dispose();
        }
        base.Dispose(disposing);
    }

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
}

/// <summary>Onde está a barra de tarefas e a área de notificação.</summary>
internal static class Taskbar
{
    public static Rectangle Rect()
    {
        IntPtr h = FindWindow("Shell_TrayWnd", null);
        if (h != IntPtr.Zero && GetWindowRect(h, out var r)) return Rectangle.FromLTRB(r.L, r.T, r.R, r.B);
        var sc = Screen.PrimaryScreen!;
        return new Rectangle(sc.Bounds.Left, sc.WorkingArea.Bottom, sc.Bounds.Width, sc.Bounds.Bottom - sc.WorkingArea.Bottom);
    }

    /// <summary>Borda esquerda da área de notificação, se o Windows expuser essa janela.</summary>
    public static int? TrayLeft()
    {
        IntPtr bar = FindWindow("Shell_TrayWnd", null);
        if (bar == IntPtr.Zero) return null;
        IntPtr tray = FindWindowEx(bar, IntPtr.Zero, "TrayNotifyWnd", null);
        if (tray == IntPtr.Zero || !GetWindowRect(tray, out var r) || r.R - r.L < 50) return null;
        return r.L;
    }

    public static bool ForegroundIsFullscreen()
    {
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero || fg == GetShellWindow() || fg == GetDesktopWindow()) return false;
        var cls = new System.Text.StringBuilder(64);
        GetClassName(fg, cls, cls.Capacity);
        if (cls.ToString() is "WorkerW" or "Progman" or "Shell_TrayWnd") return false;
        if (!GetWindowRect(fg, out var r)) return false;
        var sc = Screen.FromHandle(fg).Bounds;
        return r.L <= sc.Left && r.T <= sc.Top && r.R >= sc.Right && r.B >= sc.Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int L, T, R, B; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string cls, string? title);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string? title);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr h, out RECT r);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern IntPtr GetShellWindow();

    [DllImport("user32.dll")]
    private static extern IntPtr GetDesktopWindow();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr h, System.Text.StringBuilder sb, int max);
}
