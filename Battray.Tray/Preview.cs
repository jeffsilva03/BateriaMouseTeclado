using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using Battray.Providers;

namespace Battray.Tray;

/// <summary>Ferramentas para escolher o visual: folha PNG e demo ao vivo na bandeja.</summary>
internal static class Preview
{
    private static readonly BatteryReading?[] Samples =
    [
        new("", 61, ChargeStatus.Discharging),
        new("", 95, ChargeStatus.Discharging),
        new("", 79, ChargeStatus.Charging),
        new("", 12, ChargeStatus.Discharging),
        new("", 100, ChargeStatus.Full),
        new("", 8, ChargeStatus.Discharging),
        null,
    ];

    public static string Label(IconStyle s) => s switch
    {
        IconStyle.Pixel => "A · pixel",
        IconStyle.PixelBar => "B · pixel + barra",
        IconStyle.PixelBlock => "C · pixel no bloco",
        IconStyle.Condensed => "D · condensada",
        IconStyle.Block => "E · bloco (atual)",
        _ => s.ToString(),
    };

    /// <summary>Folha PNG: uma linha por estilo, colunas = estados; 1:1 e ampliado ×4.</summary>
    public static void Save(string dir)
    {
        Directory.CreateDirectory(dir);
        var styles = Enum.GetValues<IconStyle>();
        const int size = 16, zoom = 5, pad = 10, gap = 12;
        int cellZ = size * zoom + gap;
        int real = Samples.Length * (size + 6);

        using var sheet = new Bitmap(pad * 3 + real + Samples.Length * cellZ, pad * 2 + styles.Length * cellZ);
        using var g = Graphics.FromImage(sheet);
        g.Clear(ColorTranslator.FromHtml("#1C1C1C"));
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;

        for (int row = 0; row < styles.Length; row++)
        {
            int y = pad + row * cellZ;
            for (int col = 0; col < Samples.Length; col++)
            {
                using var icon = IconRenderer.RenderBitmap(Samples[col], styles[row], size);
                g.DrawImageUnscaled(icon, pad + col * (size + 6), y + (cellZ - gap - size) / 2);             // tamanho real
                g.DrawImage(icon, pad * 2 + real + col * cellZ, y, size * zoom, size * zoom);               // ampliado
            }
        }
        sheet.Save(Path.Combine(dir, "preview.png"), ImageFormat.Png);
    }

    /// <summary>Um ícone por estilo na bandeja, alternando entre os estados a cada 2,5 s.</summary>
    public static void RunDemo()
    {
        var styles = Enum.GetValues<IconStyle>();
        var menu = new ContextMenuStrip();
        menu.Items.Add("Sair da demo", null, (_, _) => Application.Exit());

        var icons = styles.Select(s => new NotifyIcon
        {
            Icon = IconRenderer.Render(Samples[0], s),
            Text = Label(s),
            ContextMenuStrip = menu,
            Visible = true,
        }).ToArray();

        int step = 0;
        var timer = new System.Windows.Forms.Timer { Interval = 2500 };
        timer.Tick += (_, _) =>
        {
            step = (step + 1) % Samples.Length;
            for (int i = 0; i < styles.Length; i++)
            {
                var old = icons[i].Icon;
                icons[i].Icon = IconRenderer.Render(Samples[step], styles[i]);
                old?.Dispose();
            }
        };
        timer.Start();

        Application.ApplicationExit += (_, _) => { foreach (var i in icons) { i.Visible = false; i.Dispose(); } };
        Application.Run();
    }
}
