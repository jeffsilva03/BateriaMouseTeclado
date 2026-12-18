using System.Runtime.InteropServices;

namespace Battray.Providers;

/// <summary>
/// Lê a bateria que o próprio Windows mostra para um dispositivo Bluetooth (o mesmo número de
/// Configurações &gt; Bluetooth e dispositivos). O Windows guarda o nível do "Battery Service" do
/// Bluetooth LE na propriedade {104EA319-6EE2-4701-BD47-8DDBF425BBE5},2 do dispositivo; aqui só
/// lemos essa propriedade, sem falar com o teclado.
/// Usado para o K524RGB-PRO, que só informa a bateria no modo Bluetooth (aparece como "BT5.0 Keyboard").
/// </summary>
public sealed class BluetoothBatteryProvider(string name, params string[] deviceNames) : IBatteryProvider
{
    public string Name => name;

    private static readonly bool Debug = Environment.GetEnvironmentVariable("BATTRAY_DEBUG") == "1";

    public BatteryReading? ReadBattery()
    {
        if (!OperatingSystem.IsWindows()) return null;
        var all = Enumerate();
        if (Debug)
            foreach (var d in all) Console.Error.WriteLine($"[debug] Bluetooth: \"{d.Name}\" {d.Percent}% conectado={d.Connected} {d.InstanceId}");

        // Primeiro o nome exato; senão, algo com cara de teclado; senão, se só houver um aparelho, ele.
        var hit = all.FirstOrDefault(d => deviceNames.Any(n => string.Equals(d.Name, n, StringComparison.OrdinalIgnoreCase)))
               ?? all.FirstOrDefault(d => d.Name.Contains("keyboard", StringComparison.OrdinalIgnoreCase) ||
                                          d.Name.Contains("teclado", StringComparison.OrdinalIgnoreCase) ||
                                          d.Name.Contains("BT5.0", StringComparison.OrdinalIgnoreCase))
               ?? (all.Count == 1 ? all[0] : null);
        if (hit is null) return null;
        if (!hit.Connected) return null;  // teclado desligado ou no modo 2.4G: o número do Windows estaria velho
        return new BatteryReading(name, hit.Percent, ChargeStatus.Discharging, $"Bluetooth \"{hit.Name}\"");
    }

    public sealed record BtDevice(string Name, int Percent, bool Connected, string InstanceId);

    /// <summary>
    /// Todos os dispositivos Bluetooth presentes que têm nível de bateria. O nível costuma ficar num nó
    /// de serviço (BTHLEDEVICE\{0000180f...}, com nome genérico), e o nome de verdade ("BT5.0 Keyboard")
    /// no nó principal (BTHLE\DEV_...). Os dois têm o mesmo ContainerId, que é usado para juntar.
    /// </summary>
    public static List<BtDevice> Enumerate()
    {
        var names = new Dictionary<Guid, string>();
        var levels = new List<(Guid Container, int Pct, bool Connected, string Name, string Id)>();
        IntPtr set = SetupDiGetClassDevsW(IntPtr.Zero, null, IntPtr.Zero, DIGCF_ALLCLASSES | DIGCF_PRESENT);
        if (set == new IntPtr(-1)) return [];
        try
        {
            var info = new SP_DEVINFO_DATA { cbSize = (uint)Marshal.SizeOf<SP_DEVINFO_DATA>() };
            for (uint i = 0; SetupDiEnumDeviceInfo(set, i, ref info); i++)
            {
                string id = InstanceId(set, ref info);
                bool main = id.StartsWith(@"BTHLE\DEV_", StringComparison.OrdinalIgnoreCase) ||
                            id.StartsWith(@"BTHENUM\DEV_", StringComparison.OrdinalIgnoreCase);
                bool service = id.StartsWith(@"BTHLEDEVICE\", StringComparison.OrdinalIgnoreCase) ||
                               id.StartsWith(@"BTHENUM\", StringComparison.OrdinalIgnoreCase);
                if (!main && !service) continue;

                Guid container = GuidProp(set, ref info, ContainerKey) ?? Guid.NewGuid();
                string devName = StringProp(set, ref info, FriendlyNameKey) ?? StringProp(set, ref info, DescKey) ?? "";
                if (main && devName.Length > 0) names[container] = devName;

                var key = BatteryKey;
                if (!SetupDiGetDevicePropertyW(set, ref info, ref key, out uint type, out byte level, 1, out _, 0)) continue;
                if (type != DEVPROP_TYPE_BYTE || level > 100) continue;
                bool connected = BoolProp(set, ref info, ConnectedKey) ?? true;
                levels.Add((container, level, connected, devName, id));
            }
        }
        finally { SetupDiDestroyDeviceInfoList(set); }

        return levels
            .GroupBy(l => l.Container)
            .Select(g =>
            {
                var best = g.OrderByDescending(l => l.Connected).First();
                string name = names.TryGetValue(g.Key, out var n) ? n : best.Name;
                return new BtDevice(name, best.Pct, g.Any(l => l.Connected), best.Id);
            })
            .ToList();
    }

    private static Guid? GuidProp(IntPtr set, ref SP_DEVINFO_DATA info, DEVPROPKEY key)
    {
        var buf = new byte[16];
        if (!SetupDiGetDevicePropertyW(set, ref info, ref key, out uint type, buf, 16, out _, 0) || type != DEVPROP_TYPE_GUID) return null;
        return new Guid(buf);
    }

    private static bool? BoolProp(IntPtr set, ref SP_DEVINFO_DATA info, DEVPROPKEY key)
    {
        if (!SetupDiGetDevicePropertyW(set, ref info, ref key, out uint type, out byte v, 1, out _, 0) || type != DEVPROP_TYPE_BOOLEAN) return null;
        return v != 0;
    }

    private static string InstanceId(IntPtr set, ref SP_DEVINFO_DATA info)
    {
        var buf = new char[512];
        return SetupDiGetDeviceInstanceIdW(set, ref info, buf, (uint)buf.Length, out uint n)
            ? new string(buf, 0, (int)Math.Max(0, n - 1)) : "";
    }

    private static string? StringProp(IntPtr set, ref SP_DEVINFO_DATA info, DEVPROPKEY key)
    {
        var buf = new byte[1024];
        if (!SetupDiGetDevicePropertyW(set, ref info, ref key, out uint type, buf, (uint)buf.Length, out uint size, 0)) return null;
        if (type != DEVPROP_TYPE_STRING || size < 2) return null;
        return System.Text.Encoding.Unicode.GetString(buf, 0, (int)size).TrimEnd('\0');
    }

    // ---- SetupAPI ----

    private const uint DIGCF_PRESENT = 0x2, DIGCF_ALLCLASSES = 0x4;
    private const uint DEVPROP_TYPE_BYTE = 0x3, DEVPROP_TYPE_STRING = 0x12, DEVPROP_TYPE_GUID = 0xD, DEVPROP_TYPE_BOOLEAN = 0x11;

    private static readonly DEVPROPKEY BatteryKey = new(new Guid("104EA319-6EE2-4701-BD47-8DDBF425BBE5"), 2);
    private static readonly DEVPROPKEY FriendlyNameKey = new(new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), 14);
    private static readonly DEVPROPKEY ContainerKey = new(new Guid("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c"), 2);
    private static readonly DEVPROPKEY ConnectedKey = new(new Guid("83DA6326-97A6-4088-9453-A1923F573B29"), 15);
    private static readonly DEVPROPKEY DescKey = new(new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), 2);

    [StructLayout(LayoutKind.Sequential)]
    private struct DEVPROPKEY(Guid fmtid, uint pid)
    {
        public Guid fmtid = fmtid;
        public uint pid = pid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SP_DEVINFO_DATA
    {
        public uint cbSize;
        public Guid ClassGuid;
        public uint DevInst;
        public IntPtr Reserved;
    }

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SetupDiGetClassDevsW(IntPtr classGuid, string? enumerator, IntPtr hwnd, uint flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiEnumDeviceInfo(IntPtr set, uint index, ref SP_DEVINFO_DATA info);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetupDiGetDeviceInstanceIdW(IntPtr set, ref SP_DEVINFO_DATA info, char[] buf, uint size, out uint required);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiGetDevicePropertyW(IntPtr set, ref SP_DEVINFO_DATA info, ref DEVPROPKEY key,
        out uint type, byte[] buf, uint size, out uint required, uint flags);

    [DllImport("setupapi.dll", SetLastError = true, EntryPoint = "SetupDiGetDevicePropertyW")]
    private static extern bool SetupDiGetDevicePropertyW(IntPtr set, ref SP_DEVINFO_DATA info, ref DEVPROPKEY key,
        out uint type, out byte value, uint size, out uint required, uint flags);
}
