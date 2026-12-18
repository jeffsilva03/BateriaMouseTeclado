using HidSharp;

namespace Battray.Redragon;

/// <summary>
/// Uma coleção HID (no Windows, cada coleção de nível superior aparece como um dispositivo
/// separado). Guarda o que os protocolos precisam para decidir se vale a pena perguntar.
/// </summary>
public sealed class HidCollection
{
    public required HidDevice Device { get; init; }
    public int Vid => Device.VendorID;
    public int Pid => Device.ProductID;
    public ushort UsagePage { get; init; }
    public ushort Usage { get; init; }
    public int InLen { get; init; }
    public int OutLen { get; init; }
    public int FeatLen { get; init; }
    public string Product { get; init; } = "";

    /// <summary>Interface USB (o "mi_01" do caminho no Windows), ou -1 se não der para saber.</summary>
    public int Interface { get; init; } = -1;

    public bool Is(ushort page, ushort usage) => UsagePage == page && Usage == usage;
    public bool IsVendor => UsagePage >= 0xFF00;

    public override string ToString() =>
        $"{Vid:X4}:{Pid:X4} if{(Interface < 0 ? "?" : Interface.ToString())} " +
        $"página {UsagePage:X4}:{Usage:X4} entrada {InLen} saída {OutLen} feature {FeatLen} \"{Product}\"";

    public static List<HidCollection> All()
    {
        var list = new List<HidCollection>();
        foreach (var d in DeviceList.Local.GetHidDevices())
        {
            try { list.Add(From(d)); } catch { /* dispositivo sumiu ou negou acesso ao descritor */ }
        }
        return list;
    }

    private static HidCollection From(HidDevice d)
    {
        ushort page = 0, usage = 0;
        try
        {
            var item = d.GetReportDescriptor().DeviceItems.FirstOrDefault();
            uint u = item?.Usages.GetAllValues().FirstOrDefault() ?? 0;
            page = (ushort)(u >> 16);
            usage = (ushort)(u & 0xFFFF);
        }
        catch { }

        string name = "";
        try { name = d.GetProductName() ?? ""; } catch { }

        return new HidCollection
        {
            Device = d,
            UsagePage = page,
            Usage = usage,
            InLen = Safe(d.GetMaxInputReportLength),
            OutLen = Safe(d.GetMaxOutputReportLength),
            FeatLen = Safe(d.GetMaxFeatureReportLength),
            Product = name,
            Interface = ParseInterface(d.DevicePath),
        };
    }

    private static int Safe(Func<int> f) { try { return f(); } catch { return 0; } }

    private static int ParseInterface(string path)
    {
        int i = path.IndexOf("mi_", StringComparison.OrdinalIgnoreCase);
        if (i < 0 || i + 5 > path.Length) return -1;
        return int.TryParse(path.AsSpan(i + 3, 2), System.Globalization.NumberStyles.HexNumber, null, out int n) ? n : -1;
    }
}

/// <summary>Pequenos utilitários de leitura/escrita usados pelos protocolos.</summary>
internal static class HidIo
{
    public static bool Debug => Environment.GetEnvironmentVariable("BATTRAY_DEBUG") == "1";

    public static void Log(string msg)
    {
        if (Debug) Console.Error.WriteLine("[debug] " + msg);
    }

    public static string Hex(byte[] b, int n = -1) =>
        BitConverter.ToString(b, 0, n < 0 ? b.Length : Math.Min(n, b.Length)).Replace('-', ' ');

    public static HidStream? Open(HidCollection c)
    {
        try { return c.Device.Open(); }
        catch (Exception e) { Log($"não abriu {c}: {e.Message}"); return null; }
    }

    /// <summary>Descarta relatórios que já estavam na fila, para não confundir com a resposta.</summary>
    public static void Drain(HidStream s, int len)
    {
        var buf = new byte[Math.Max(len, 1)];
        int old = s.ReadTimeout;
        s.ReadTimeout = 5;
        try
        {
            for (int i = 0; i < 32; i++) s.Read(buf, 0, buf.Length);
        }
        catch { /* timeout = fila vazia */ }
        finally { s.ReadTimeout = old; }
    }

    /// <summary>Lê um relatório; null em timeout. Lança IOException se o dispositivo sumiu.</summary>
    public static byte[]? Read(HidStream s, int len, int timeoutMs)
    {
        if (timeoutMs <= 0) return null;
        s.ReadTimeout = timeoutMs;
        var buf = new byte[len];
        try
        {
            int n = s.Read(buf, 0, buf.Length);
            if (n <= 0) return null;
            if (n < buf.Length) Array.Resize(ref buf, n);
            return buf;
        }
        catch (TimeoutException) { return null; }
    }
}
