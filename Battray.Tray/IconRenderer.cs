using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using Battray.Providers;

namespace Battray.Tray;

public enum IconStyle
{
    Pixel,        // A: dígitos pixel nítidos, sem fundo, cor indica o estado
    PixelBar,     // B: A + barrinha de nível embaixo
    PixelBlock,   // C: dígitos pixel escuros sobre bloco colorido
    Condensed,    // D: fonte Bahnschrift condensada, grande, sem fundo
    Block,        // E: estilo original (Segoe UI sobre bloco)
}

/// <summary>Desenha o ícone de bandeja de um dispositivo no estilo escolhido.</summary>
internal static class IconRenderer
{
    //private static readonly Color Light = ColorTranslator.FromHtml("#F1EFE8");
    //private static readonly Color Green = ColorTranslator.FromHtml("#5DCAA5");
    //private static readonly Color Red = ColorTranslator.FromHtml("#F09595");
    private static readonly Color Gray = ColorTranslator.FromHtml("#888780");
    private static readonly Color Ink = ColorTranslator.FromHtml("#2C2C2A");
    private static readonly Color Track = Color.FromArgb(70, 255, 255, 255);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);

    public static Icon Render(BatteryReading? r, IconStyle style)
    {
        // Tamanho real do ícone da bandeja (16 px a 100%, 20 a 125%, 24 a 150%...).
        using var bmp = RenderBitmap(r, style, SystemInformation.SmallIconSize.Width);
        return ToIcon(bmp);
    }

    public static Icon ToIcon(Bitmap bmp)
    {
        IntPtr h = bmp.GetHicon();
        try
        {
            using var tmp = Icon.FromHandle(h);
            return (Icon)tmp.Clone(); // cópia com handle próprio
        }
        finally { DestroyIcon(h); }
    }

    public static Bitmap RenderBitmap(BatteryReading? r, IconStyle style, int size)
    {
        var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.Transparent);

        Color state = StateColor(r);
        bool full = r?.Percent >= 100;
        string text = r?.Percent is int p ? p.ToString() : "--";

        switch (style)
        {
            case IconStyle.Pixel:
                if (full) DrawCheck(g, size, state, 0.12f);
                else PixelFont.Draw(g, text, size, state, top: null);
                break;

            case IconStyle.PixelBar:
            {
                int s = Math.Max(1, size / 16);
                int barH = 2 * s, barY = size - barH;
                if (full) DrawCheck(g, size, state, 0.12f, yShift: -s);
                else PixelFont.Draw(g, text, size, state, top: 1 * s);
                g.FillRectangle(new SolidBrush(Track), 0, barY, size, barH);
                int w = r?.Percent is int pct ? Math.Max(s, size * pct / 100) : 0;
                g.FillRectangle(new SolidBrush(state), 0, barY, w, barH);
                break;
            }

            case IconStyle.PixelBlock:
                FillBlock(g, size, state, radius: size * 0.19f);
                if (full) DrawCheck(g, size, Ink, 0.12f);
                else PixelFont.Draw(g, text, size, Ink, top: null);
                break;

            case IconStyle.Condensed:
                if (full) DrawCheck(g, size, state, 0.12f);
                else DrawVector(g, text, size, state, "Bahnschrift", FontStyle.Bold, maxW: 1.0f, maxH: 0.82f, condensedX: 0.78f);
                break;

            case IconStyle.Block:
            default:
                FillBlock(g, size, state, radius: size * 0.22f);
                if (full) DrawCheck(g, size, Ink, 0.12f);
                else DrawVector(g, text, size, Ink, "Segoe UI", FontStyle.Bold, maxW: 0.86f, maxH: 0.62f, condensedX: 1f);
                break;
        }
        return bmp;
    }

    /// <summary>Mesma regra de cores dos ícones de mouse/teclado (DeviceIcons).</summary>
    private static Color StateColor(BatteryReading? r) => DeviceIcons.StateColor(r);

    private static void FillBlock(Graphics g, int size, Color c, float radius)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = RoundedRect(new RectangleF(0, 0, size, size), radius);
        using var b = new SolidBrush(c);
        g.FillPath(b, path);
        g.SmoothingMode = SmoothingMode.None;
    }

    /// <summary>Texto vetorial (suavizado), escalado para caber e centralizado.</summary>
    private static void DrawVector(Graphics g, string text, int size, Color c, string font,
                                   FontStyle fs, float maxW, float maxH, float condensedX)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        using var family = FontFamily.Families.FirstOrDefault(f => f.Name == font) ?? new FontFamily("Segoe UI");

        for (float em = size * 1.2f; em > 4; em -= 0.25f)
        {
            using var path = new GraphicsPath();
            path.AddString(text, family, (int)fs, em, PointF.Empty, StringFormat.GenericTypographic);
            using (var squeeze = new Matrix()) { squeeze.Scale(condensedX, 1); path.Transform(squeeze); }
            var b = path.GetBounds();
            if (b.Width > size * maxW || b.Height > size * maxH) continue;

            using var m = new Matrix();
            m.Translate((size - b.Width) / 2f - b.X, (size - b.Height) / 2f - b.Y);
            path.Transform(m);
            using var brush = new SolidBrush(c);
            g.FillPath(brush, path);
            return;
        }
    }

    private static void DrawCheck(Graphics g, int size, Color c, float _, int yShift = 0)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(c, Math.Max(2f, size / 8f))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round,
        };
        float s = size;
        g.DrawLines(pen, new[]
        {
            new PointF(s * 0.20f, s * 0.52f + yShift),
            new PointF(s * 0.41f, s * 0.72f + yShift),
            new PointF(s * 0.80f, s * 0.30f + yShift),
        });
        g.SmoothingMode = SmoothingMode.None;
    }

    private static GraphicsPath RoundedRect(RectangleF r, float radius)
    {
        float d = radius * 2;
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}

/// <summary>
/// Fonte de pixels 6×10 com traço de 2 px, desenhada à mão para ficar nítida em
/// 16 px (sem suavização). Em telas com escala maior, cada pixel vira um bloco N×N.
/// </summary>
internal static class PixelFont
{
    private const int W = 6, H = 10, Gap = 2;

    private static readonly Dictionary<char, string[]> Glyphs = new()
    {
        ['0'] = [".####.", "######", "##..##", "##..##", "##..##", "##..##", "##..##", "##..##", "######", ".####."],
        ['1'] = ["..##..", ".###..", "####..", "..##..", "..##..", "..##..", "..##..", "..##..", "######", "######"],
        ['2'] = [".####.", "######", "##..##", "....##", "...###", "..###.", ".###..", "###...", "######", "######"],
        ['3'] = [".####.", "######", "##..##", "....##", "..###.", "..###.", "....##", "##..##", "######", ".####."],
        ['4'] = ["...###", "..####", ".##.##", "##..##", "##..##", "######", "######", "....##", "....##", "....##"],
        ['5'] = ["######", "######", "##....", "#####.", "######", "....##", "....##", "##..##", "######", ".####."],
        ['6'] = [".####.", "######", "##....", "#####.", "######", "##..##", "##..##", "##..##", "######", ".####."],
        ['7'] = ["######", "######", "....##", "...##.", "...##.", "..##..", "..##..", ".##...", ".##...", ".##..."],
        ['8'] = [".####.", "######", "##..##", "##..##", ".####.", "######", "##..##", "##..##", "######", ".####."],
        ['9'] = [".####.", "######", "##..##", "##..##", "######", ".#####", "....##", "##..##", "######", ".####."],
        ['-'] = ["......", "......", "......", "......", ".####.", ".####.", "......", "......", "......", "......"],
    };

    /// <param name="top">Linha do topo; null = centraliza na vertical.</param>
    public static void Draw(Graphics g, string text, int size, Color color, int? top)
    {
        int s = Math.Max(1, size / 16); // escala inteira = pixels sempre nítidos
        int width = (text.Length * W + (text.Length - 1) * Gap) * s;
        int x0 = (size - width) / 2;
        int y0 = top ?? (size - H * s) / 2;

        g.SmoothingMode = SmoothingMode.None;
        using var brush = new SolidBrush(color);
        for (int i = 0; i < text.Length; i++)
        {
            if (!Glyphs.TryGetValue(text[i], out var rows)) continue;
            int gx = x0 + i * (W + Gap) * s;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    if (rows[y][x] == '#')
                        g.FillRectangle(brush, gx + x * s, y0 + y * s, s, s);
        }
    }
}
