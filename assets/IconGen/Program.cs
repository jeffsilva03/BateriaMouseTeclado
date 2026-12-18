using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

// Ícone oficial do Battray: mouse + teclado + barra de nível.
// Uso: dotnet run -- <saida.ico> [folha-de-conferencia.png]
int[] sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256];
string icoPath = args.Length > 0 ? args[0] : Path.Combine("..", "battray.ico");
var images = sizes.Select(Art.Render).ToArray();
IcoWriter.Save(icoPath, images);
Console.WriteLine($"{icoPath}: {string.Join(", ", sizes)} px");

if (args.Length > 1)
{
    using var sheet = new Bitmap(1180, 420);
    using var g = Graphics.FromImage(sheet);
    g.Clear(ColorTranslator.FromHtml("#111316"));
    g.FillRectangle(Brushes.WhiteSmoke, 0, 310, 1180, 110);
    int x = 10;
    foreach (var b in images.Take(8)) { g.DrawImage(b, new Rectangle(x, 10, b.Width, b.Height)); g.DrawImage(b, new Rectangle(x, 320, Math.Min(b.Width, 80), Math.Min(b.Height, 80))); x += b.Width + 14; }
    g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half;
    x = 10;
    foreach (var b in images.Take(5)) { g.DrawImage(b, new Rectangle(x, 150, b.Width * 5, b.Height * 5)); x += b.Width * 5 + 14; }
    sheet.Save(args[1], ImageFormat.Png);
}

static class Art
{
    static readonly Brush Tile = B("#3B4B5E"), White = B("#FFFFFF"), Green = B("#4FD792"), Dim = B("#74859A");
    static Brush B(string hex) => new SolidBrush(ColorTranslator.FromHtml(hex));

    public static Bitmap Render(int size)
    {
        var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        // Até 24 px: versão simplificada, alinhada a uma grade de 16 pixels.
        if (size <= 24) { g.ScaleTransform(size / 16f, size / 16f); Small(g); }
        else { g.ScaleTransform(size / 256f, size / 256f); Large(g); }
        return bmp;
    }

    static void Large(Graphics g)
    {
        Fill(g, Tile, 0, 0, 256, 256, 56);
        Mouse(g, 22, 40, 78, 124, 10, 0.40f);
        for (int r = 0; r < 3; r++)
            for (int c = 0; c < 3; c++)
                Fill(g, White, 118 + c * 42, 40 + r * 45, 32, 34, 7);
        Fill(g, Dim, 22, 186, 212, 30, 15);
        Fill(g, Green, 22, 186, 148, 30, 15);
    }

    static void Small(Graphics g)
    {
        Fill(g, Tile, 0, 0, 16, 16, 3);
        Mouse(g, 1, 2, 5, 8, 1, 3 / 8f);
        for (int r = 0; r < 3; r++)
            for (int c = 0; c < 2; c++)
                g.FillRectangle(White, 8 + c * 4, 2 + r * 3, 3, 2);
        g.FillRectangle(Dim, 1, 12, 14, 2);
        g.FillRectangle(Green, 1, 12, 10, 2);
    }

    /// <summary>Mouse em três peças: dois botões brancos e o corpo verde.</summary>
    static void Mouse(Graphics g, float x, float y, float w, float h, float gap, float buttons)
    {
        using var body = RoundRect(x, y, w, h, w * 0.48f);
        float bh = h * buttons, bw = (w - gap) / 2;
        Part(White, x, y, bw, bh);
        Part(White, x + bw + gap, y, bw, bh);
        Part(Green, x, y + bh + gap, w, h - bh - gap);

        void Part(Brush b, float px, float py, float pw, float ph)
        {
            var saved = g.Save();
            g.SetClip(new RectangleF(px, py, pw, ph));
            g.FillPath(b, body);
            g.Restore(saved);
        }
    }

    static void Fill(Graphics g, Brush b, float x, float y, float w, float h, float r)
    {
        using var p = RoundRect(x, y, w, h, r);
        g.FillPath(b, p);
    }

    static GraphicsPath RoundRect(float x, float y, float w, float h, float r)
    {
        float d = Math.Min(r * 2, Math.Min(w, h));
        var p = new GraphicsPath();
        p.AddArc(x, y, d, d, 180, 90);
        p.AddArc(x + w - d, y, d, d, 270, 90);
        p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        p.AddArc(x, y + h - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}

static class IcoWriter
{
    /// <summary>Grava um .ico: BMP de 32 bits até 128 px, PNG em 256 px (padrão do Windows).</summary>
    public static void Save(string path, Bitmap[] images)
    {
        var blobs = images.Select(b => b.Width >= 256 ? Png(b) : Dib(b)).ToArray();
        using var w = new BinaryWriter(File.Create(path));
        w.Write((short)0); w.Write((short)1); w.Write((short)images.Length);
        int offset = 6 + 16 * images.Length;
        for (int i = 0; i < images.Length; i++)
        {
            byte dim = (byte)(images[i].Width >= 256 ? 0 : images[i].Width); // 0 = 256
            w.Write(dim); w.Write(dim); w.Write((short)0);
            w.Write((short)1); w.Write((short)32);
            w.Write(blobs[i].Length); w.Write(offset);
            offset += blobs[i].Length;
        }
        foreach (var blob in blobs) w.Write(blob);
    }

    static byte[] Png(Bitmap b)
    {
        using var ms = new MemoryStream();
        b.Save(ms, ImageFormat.Png);
        return ms.ToArray();
    }

    static byte[] Dib(Bitmap b)
    {
        int n = b.Width, mask = (n + 31) / 32 * 4 * n;
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write(40); w.Write(n); w.Write(n * 2); w.Write((short)1); w.Write((short)32);
        w.Write(0); w.Write(n * n * 4 + mask); w.Write(0L); w.Write(0L);
        for (int y = n - 1; y >= 0; y--)
            for (int x = 0; x < n; x++)
                w.Write(b.GetPixel(x, y).ToArgb()); // little-endian = BGRA
        w.Write(new byte[mask]); // a transparência vem do canal alfa
        w.Flush();
        return ms.ToArray();
    }
}
