using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using Battray.Providers;

namespace Battray.Tray;

public enum DeviceKind { Mouse, Keyboard, Headset, Gamepad, Other }

public enum GlyphStyle
{
    Solid,     // 1: silhueta cheia
    Outline,   // 2: contorno
    Parts,     // 3: peças separadas (botões / teclas)
    Level,     // 4: silhueta que "esvazia" conforme a bateria
    Bar,       // 5: silhueta + barrinha de nível
}

/// <summary>Ícones 16×16 de mouse e teclado, desenhados pixel a pixel. A cor indica o nível.</summary>
internal static class DeviceIcons
{
    private static readonly Color Blue = ColorTranslator.FromHtml("#5AB4FF");
    private static readonly Color Amber = ColorTranslator.FromHtml("#FFC04D");
    private static readonly Color Red = ColorTranslator.FromHtml("#FF6B6B");
    private static readonly Color Green = ColorTranslator.FromHtml("#4FD792");
    private static readonly Color Gray = ColorTranslator.FromHtml("#888780");
    private static readonly Color Dim = ColorTranslator.FromHtml("#5A5A5A");

    // Faixas pedidas: verde 70-100%, amarelo 30-69%, vermelho abaixo de 30%.
    public const int GreenFrom = 70;
    public const int YellowFrom = 30;

    public static Color StateColor(BatteryReading? r) => r switch
    {
        null or { Percent: null } => Gray,
        { Status: ChargeStatus.Charging } => Blue,
        { Percent: >= GreenFrom } => Green,
        { Percent: >= YellowFrom } => Amber,
        _ => Red,
    };

    public static Icon Render(BatteryReading? r, DeviceKind kind, GlyphStyle style)
    {
        using var bmp = RenderBitmap(r, kind, style, SystemInformation.SmallIconSize.Width);
        return IconRenderer.ToIcon(bmp);
    }

    public static Bitmap RenderBitmap(BatteryReading? r, DeviceKind kind, GlyphStyle style, int size)
    {
        var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.Transparent);

        int s = Math.Max(1, size / 16), off = (size - 16 * s) / 2; // escala inteira = nítido
        var rows = Glyph(kind, style);
        bool mouse = kind == DeviceKind.Mouse;
        int pct = Math.Clamp(r?.Percent ?? 0, 0, 100);
        using var on = new SolidBrush(StateColor(r));
        using var dim = new SolidBrush(Dim);

        // Estilo Level: o mouse enche de baixo para cima (linhas 1-14); o teclado, da esquerda para a direita.
        int lit = pct == 0 ? 0 : Math.Max(1, (int)Math.Round((mouse ? 14 : 16) * pct / 100.0));
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                if (rows[y][x] != '#') continue;
                bool isLit = style != GlyphStyle.Level || r?.Percent is null || (mouse ? y >= 15 - lit : x < lit);
                g.FillRectangle(isLit ? on : dim, off + x * s, off + y * s, s, s);
            }

        if (style == GlyphStyle.Bar)
        {
            int w = pct == 0 ? 0 : Math.Max(1, (int)Math.Round(16 * pct / 100.0));
            g.FillRectangle(dim, off, off + 14 * s, 16 * s, 2 * s);
            g.FillRectangle(on, off, off + 14 * s, w * s, 2 * s);
        }
        return bmp;
    }

    private static string[] Glyph(DeviceKind kind, GlyphStyle style) => (kind, style) switch
    {
        (DeviceKind.Headset, _) => HeadsetParts,
        (DeviceKind.Gamepad, _) => GamepadParts,
        (DeviceKind.Other, _) => BatteryParts,
        (DeviceKind.Mouse, GlyphStyle.Outline) => MouseOutline,
        (DeviceKind.Mouse, GlyphStyle.Parts) => MouseParts,
        (DeviceKind.Mouse, GlyphStyle.Bar) => MouseShort,
        (DeviceKind.Mouse, _) => MouseSolid,
        (_, GlyphStyle.Outline) => KeyboardOutline,
        (_, GlyphStyle.Parts) => KeyboardParts,
        (_, GlyphStyle.Bar) => [.. KeyboardSolid[2..], Empty, Empty],
        _ => KeyboardSolid,
    };

    private const string Empty = "................";

    private static readonly string[] MouseSolid =
    [
        Empty,
        ".....######.....",
        "....########....",
        "...####..####...",
        "...####..####...",
        "...####..####...",
        "...####..####...",
        "...##########...",
        "...##########...",
        "...##########...",
        "...##########...",
        "...##########...",
        "...##########...",
        "....########....",
        ".....######.....",
        Empty,
    ];

    private static readonly string[] MouseShort =
    [
        ".....######.....",
        "....########....",
        "...####..####...",
        "...####..####...",
        "...####..####...",
        "...##########...",
        "...##########...",
        "...##########...",
        "...##########...",
        "...##########...",
        "....########....",
        ".....######.....",
        Empty, Empty, Empty, Empty,
    ];

    private static readonly string[] MouseOutline =
    [
        Empty,
        ".....######.....",
        "....########....",
        "...###....###...",
        "...##..##..##...",
        "...##..##..##...",
        "...##..##..##...",
        "...##......##...",
        "...##......##...",
        "...##......##...",
        "...##......##...",
        "...##......##...",
        "...###....###...",
        "....########....",
        ".....######.....",
        Empty,
    ];

    private static readonly string[] MouseParts =
    [
        Empty,
        ".....##..##.....",
        "....###..###....",
        "...####..####...",
        "...####..####...",
        "...####..####...",
        "...####..####...",
        Empty,
        "...##########...",
        "...##########...",
        "...##########...",
        "...##########...",
        "...##########...",
        "....########....",
        ".....######.....",
        Empty,
    ];

    private static readonly string[] KeyboardSolid =
    [
        Empty, Empty, Empty,
        ".##############.",
        "################",
        "##..#..##..#..##",
        "################",
        "##..#..##..#..##",
        "################",
        "################",
        "####........####",
        "################",
        ".##############.",
        Empty, Empty, Empty,
    ];

    private static readonly string[] KeyboardOutline =
    [
        Empty, Empty,
        ".##############.",
        "################",
        "##............##",
        "##.##.####.##.##",
        "##............##",
        "##.##.####.##.##",
        "##............##",
        "##..########..##",
        "##............##",
        "################",
        ".##############.",
        Empty, Empty, Empty,
    ];

    private static readonly string[] HeadsetParts =
    [
        Empty,
        "....########....",
        "..###......###..",
        ".##..........##.",
        ".##..........##.",
        ".##..........##.",
        Empty,
        "###..........###",
        "####........####",
        "####........####",
        "####........####",
        "####........####",
        "###..........###",
        Empty, Empty, Empty,
    ];

    private static readonly string[] GamepadParts =
    [
        Empty, Empty, Empty,
        "...###....###...",
        ".##############.",
        "###.########.###",
        "##...######.#.##",
        "###.########.###",
        "################",
        "#####......#####",
        "####........####",
        ".##..........##.",
        Empty, Empty, Empty, Empty,
    ];

    private static readonly string[] BatteryParts =
    [
        Empty, Empty, Empty, Empty,
        ".#############..",
        ".#...........###",
        ".#.#########.###",
        ".#.#########.###",
        ".#...........###",
        ".#############..",
        Empty, Empty, Empty, Empty, Empty, Empty,
    ];

    private static readonly string[] KeyboardParts =
    [
        Empty, Empty, Empty, Empty,
        ".##.##.##.##.##.",
        ".##.##.##.##.##.",
        Empty,
        ".##.##.##.##.##.",
        ".##.##.##.##.##.",
        Empty,
        ".##.########.##.",
        ".##.########.##.",
        Empty, Empty, Empty, Empty,
    ];

    /// <summary>Folha PNG para escolha: uma linha por estilo, tamanho real e ampliado.</summary>
    public static void SaveSheet(string dir)
    {
        Directory.CreateDirectory(dir);
        (string Title, BatteryReading? Reading)[] states =
        [
            ("91%", new("", 91, ChargeStatus.Discharging)),
            ("45%", new("", 45, ChargeStatus.Discharging)),
            ("12%", new("", 12, ChargeStatus.Discharging)),
            ("carregando 70%", new("", 70, ChargeStatus.Charging)),
            ("sem leitura", null),
        ];
        string[] names = ["1 · cheio", "2 · contorno", "3 · peças", "4 · nível", "5 · barra"];
        const int z = 4, big = 16 * z, pair = big * 2 + 10, colW = pair + 26, rowH = big + 26, left = 110, realW = 64, top = 40;

        using var sheet = new Bitmap(left + realW + states.Length * colW + 10, top + names.Length * rowH);
        using var g = Graphics.FromImage(sheet);
        g.Clear(ColorTranslator.FromHtml("#1C1C1C"));
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        using var font = new Font("Segoe UI", 13, GraphicsUnit.Pixel);
        using var bold = new Font("Segoe UI", 15, FontStyle.Bold, GraphicsUnit.Pixel);

        g.DrawString("real", font, Brushes.Silver, left, 12);
        for (int c = 0; c < states.Length; c++)
            g.DrawString(states[c].Title, font, Brushes.Silver, left + realW + c * colW, 12);

        for (int row = 0; row < names.Length; row++)
        {
            int y = top + row * rowH;
            var style = (GlyphStyle)row;
            g.DrawString(names[row], bold, Brushes.White, 10, y + big / 2 - 11);
            for (int k = 0; k < 2; k++)
            {
                using (var real = RenderBitmap(states[0].Reading, (DeviceKind)k, style, 16))
                    g.DrawImage(real, left + k * 24, y + big / 2 - 8, 16, 16);
                for (int c = 0; c < states.Length; c++)
                {
                    using var icon = RenderBitmap(states[c].Reading, (DeviceKind)k, style, 16);
                    g.DrawImage(icon, left + realW + c * colW + k * (big + 10), y, big, big);
                }
            }
        }
        sheet.Save(Path.Combine(dir, "icones.png"), ImageFormat.Png);
    }
}
