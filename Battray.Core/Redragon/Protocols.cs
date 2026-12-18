using Battray.Providers;
using HidSharp;

namespace Battray.Redragon;

public enum DeviceType { Mouse, Keyboard }

/// <summary>Uma leitura encontrada por um protocolo, com o receptor de onde veio.</summary>
public sealed record Found(DeviceType Type, string Protocol, int Vid, int Pid, BatteryReading Reading);

/// <summary>
/// Uma "família" de chip usada pela Redragon. A Redragon não fabrica os próprios receptores:
/// cada modelo sai com o chip de um fornecedor (Compx, Areson, Evision, Sinowealth...), e cada
/// fornecedor tem o seu jeito de pedir a bateria. Todos os pedidos aqui são só de leitura:
/// nenhum muda DPI, LED ou configuração.
/// </summary>
internal interface IProtocol
{
    string Name { get; }
    IEnumerable<Found> Scan(IReadOnlyList<HidCollection> all);
}

internal static class Proto
{
    public static IEnumerable<IGrouping<(int Vid, int Pid), HidCollection>> ByReceiver(
        IReadOnlyList<HidCollection> all, Func<HidCollection, bool> filter) =>
        all.Where(filter).GroupBy(c => (c.Vid, c.Pid));

    public static byte Sum(byte[] b, int from, int to)
    {
        int s = 0;
        for (int i = from; i < to; i++) s += b[i];
        return (byte)s;
    }

    public static BatteryReading Reading(int pct, bool charging, string detail) =>
        new("", pct, charging ? (pct >= 100 ? ChargeStatus.Full : ChargeStatus.Charging) : ChargeStatus.Discharging, detail);
}

// ---------------------------------------------------------------------------------------------
// 1) Teclados em receptores "BY" (Compx 3554:FA09 / FA08 / FB40). Mesma família do AULA F75 e do
//    Redragon Horus Pro (K618RGB-PRO). Relatório 0x13 de 20 bytes, último byte = soma dos 19 anteriores.
//    Pedido principal: 13 4A ...  → resposta 13 (CA|4A) .. .. .. [nível] [flags], flags 0x10 = no cabo.
//    Pedido alternativo (o do Battray original, testado no F75): 13 05 01 → 13 0A 01 00 04 05 [nível] [flags].
// ---------------------------------------------------------------------------------------------
internal sealed class ByKeyboardProtocol : IProtocol
{
    public string Name => "BY (teclado, relatório 0x13)";
    private const byte Id = 0x13;

    // Coleção do fabricante com relatórios de 20 bytes. Os mouses Compx usam 17, então não há confusão.
    private static bool IsChannel(HidCollection c) =>
        c.Vid == 0x3554 && (c.UsagePage == 0xFF02 || c.UsagePage == 0xFF04) && c.Usage == 0x0002 &&
        c.OutLen >= 20 && c.InLen >= 20;

    public IEnumerable<Found> Scan(IReadOnlyList<HidCollection> all)
    {
        foreach (var g in Proto.ByReceiver(all, IsChannel))
        {
            foreach (var c in g)
            {
                var r = Read(c);
                if (r is null) continue;
                yield return new Found(DeviceType.Keyboard, Name, g.Key.Vid, g.Key.Pid, r);
                break;
            }
        }
    }

    private static BatteryReading? Read(HidCollection c)
    {
        using var s = HidIo.Open(c);
        if (s is null) return null;
        int len = c.OutLen;
        try
        {
            return Query4A(s, len) ?? Query05(s, len);
        }
        catch (Exception e) { HidIo.Log($"BY {c.Vid:X4}:{c.Pid:X4}: {e.Message}"); return null; }
    }

    private static byte[] Frame(int len, byte cmd, byte packets)
    {
        var f = new byte[len];
        f[0] = Id; f[1] = cmd; f[2] = packets;
        f[19] = Proto.Sum(f, 0, 19);
        return f;
    }

    // Reenvia a cada 1,3 s dentro de 4 s: teclado cochilando costuma ignorar o primeiro pedido.
    private static BatteryReading? Query4A(HidStream s, int len)
    {
        HidIo.Drain(s, len);
        var start = DateTime.UtcNow;
        var end = start.AddSeconds(4);
        int sent = 0;
        while (DateTime.UtcNow < end)
        {
            if (DateTime.UtcNow >= start.AddMilliseconds(sent * 1300))
            {
                var req = Frame(len, 0x4A, (byte)(sent & 1));
                HidIo.Log("BY → " + HidIo.Hex(req, 20));
                s.Write(req);
                sent++;
            }
            var r = HidIo.Read(s, len, 200);
            if (r is null || r.Length < 20) continue;
            HidIo.Log("BY ← " + HidIo.Hex(r, 20));
            if (r[0] != Id || (r[1] & 0x7F) != 0x4A) continue;
            if (r.Skip(4).Take(15).All(b => b == 0)) continue;  // eco do próprio pedido
            bool sumOk = r[19] == Proto.Sum(r, 0, 19);
            bool zeroTrailer = r[19] == 0 && r[2] == 1 && r[3] == 0;
            if (!sumOk && !zeroTrailer) continue;
            int pct = r[5];
            if (pct < 1 || pct > 100) return null;
            return Proto.Reading(pct, (r[6] & 0x10) != 0, $"13 4A, flags 0x{r[6]:X2}");
        }
        return null;
    }

    private static BatteryReading? Query05(HidStream s, int len)
    {
        HidIo.Drain(s, len);
        var req = Frame(len, 0x05, 0x01);
        HidIo.Log("BY → " + HidIo.Hex(req, 20));
        s.Write(req);
        var end = DateTime.UtcNow.AddSeconds(2);
        while (DateTime.UtcNow < end)
        {
            var r = HidIo.Read(s, len, 200);
            if (r is null || r.Length < 20) continue;
            HidIo.Log("BY ← " + HidIo.Hex(r, 20));
            if (r[0] != Id || r[1] != 0x0A || r[4] != 0x04 || r[5] != 0x05) continue;
            if (r[19] != Proto.Sum(r, 0, 19)) continue;
            int pct = r[6];
            if (pct > 100) return null;
            return Proto.Reading(pct, (r[7] & 0x10) != 0, $"13 05, flags 0x{r[7]:X2}");
        }
        return null;
    }
}

// ---------------------------------------------------------------------------------------------
// 2) Mouses Compx (VID 3554), como Redragon M916 Pro, M913 tri-mode e G49 (mesmo protocolo dos
//    Kysona/ATK/VXE). Relatório 0x08 de 17 bytes: [08][cmd][0 ×14][checksum], checksum = 0x55 − soma(0..15).
//    cmd 03 = mouse conectado ao dongle? (resposta [6] = 1); cmd 04 = bateria ([6] %, [7] carregando).
// ---------------------------------------------------------------------------------------------
internal sealed class CompxMouseProtocol : IProtocol
{
    public string Name => "Compx (mouse, relatório 0x08)";

    // Receptores BY de teclado: não recebem quadros de mouse (alguns teclados acordam a cada pedido).
    private static readonly HashSet<int> KeyboardPids = [0xFA08, 0xFA09, 0xFB40];

    private static bool IsChannel(HidCollection c) =>
        c.Vid == 0x3554 && !KeyboardPids.Contains(c.Pid) &&
        ((c.OutLen == 17 && c.InLen == 17) || (c.IsVendor && c.OutLen >= 17 && c.InLen >= 17));

    public IEnumerable<Found> Scan(IReadOnlyList<HidCollection> all)
    {
        foreach (var g in Proto.ByReceiver(all, IsChannel))
        {
            // O canal da bateria é o FF02:0002 quando existe: tenta ele primeiro.
            foreach (var c in g.OrderByDescending(c => c.Is(0xFF02, 0x0002)))
            {
                var r = Read(c);
                if (r is null) continue;
                yield return new Found(DeviceType.Mouse, Name, g.Key.Vid, g.Key.Pid, r);
                break;
            }
        }
    }

    private static BatteryReading? Read(HidCollection c)
    {
        using var s = HidIo.Open(c);
        if (s is null) return null;
        try
        {
            var online = Query(s, c, 0x03);
            if (online is not null && online[6] == 0)
            {
                HidIo.Log($"Compx {c.Vid:X4}:{c.Pid:X4}: dongle diz que o mouse está desconectado/dormindo");
                return null;
            }
            var r = Query(s, c, 0x04);
            if (r is null || r[6] > 100) return null;
            int mv = (r[8] << 8) | r[9];
            return Proto.Reading(r[6], r[7] != 0, $"08 04, {mv} mV");
        }
        catch (Exception e) { HidIo.Log($"Compx {c.Vid:X4}:{c.Pid:X4}: {e.Message}"); return null; }
    }

    private static byte Checksum(byte[] b) => (byte)(0x55 - Proto.Sum(b, 0, 16));

    private static byte[]? Query(HidStream s, HidCollection c, byte cmd)
    {
        var req = new byte[Math.Max(17, c.OutLen)];
        req[0] = 0x08; req[1] = cmd;
        req[16] = Checksum(req);
        HidIo.Drain(s, c.InLen);
        HidIo.Log("Compx → " + HidIo.Hex(req, 17));
        s.Write(req);
        var end = DateTime.UtcNow.AddMilliseconds(600);
        while (DateTime.UtcNow < end)
        {
            var r = HidIo.Read(s, Math.Max(17, c.InLen), 150);
            if (r is null || r.Length < 17) continue;
            HidIo.Log("Compx ← " + HidIo.Hex(r, 17));
            if (r[0] == 0x08 && r[1] == cmd && r[16] == Checksum(r)) return r;
        }
        return null;
    }
}

// ---------------------------------------------------------------------------------------------
// 3) Mouses Areson (VID 25A7), como Redragon M913 Impact Elite, M915RGB-WL, M808-KS Storm Pro.
//    Pedido "GetPower" por SET_FEATURE na coleção FF02:0002: [08][04][0 ×14][0x55 − soma].
//    Resposta como relatório de entrada na coleção FF01:0000: [09][04][00] .. .. .. [nível 0..10] [carregando].
// ---------------------------------------------------------------------------------------------
internal sealed class AresonMouseProtocol : IProtocol
{
    public string Name => "Areson (mouse, GetPower)";

    // FA7B / FA7C usam outra escala de nível; ficam de fora para não mostrar porcentagem errada.
    private static readonly HashSet<int> OtherScale = [0xFA7B, 0xFA7C];

    public IEnumerable<Found> Scan(IReadOnlyList<HidCollection> all)
    {
        foreach (var g in Proto.ByReceiver(all, c => c.Vid == 0x25A7 && !OtherScale.Contains(c.Pid)))
        {
            var cmds = g.Where(c => c.Is(0xFF02, 0x0002) && c.FeatLen >= 17).ToList();
            var replies = g.Where(c => c.Is(0xFF01, 0x0000) && c.InLen >= 17).ToList();
            BatteryReading? found = null;
            foreach (var cmd in cmds)
            {
                foreach (var rep in replies)
                {
                    found = Read(cmd, rep);
                    if (found is not null) break;
                }
                if (found is not null) break;
            }
            if (found is not null) yield return new Found(DeviceType.Mouse, Name, g.Key.Vid, g.Key.Pid, found);
        }
    }

    private static BatteryReading? Read(HidCollection cmdColl, HidCollection replyColl)
    {
        using var cmd = HidIo.Open(cmdColl);
        using var rep = HidIo.Open(replyColl);
        if (cmd is null || rep is null) return null;
        var req = new byte[Math.Max(17, cmdColl.FeatLen)];
        req[0] = 0x08; req[1] = 0x04;
        req[16] = (byte)(0x55 - Proto.Sum(req, 0, 16));
        try
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                if (attempt > 0) Thread.Sleep(200);
                HidIo.Drain(rep, replyColl.InLen);
                HidIo.Log("Areson → " + HidIo.Hex(req, 17));
                cmd.SetFeature(req);
                var r = HidIo.Read(rep, replyColl.InLen, 1800);
                if (r is null || r.Length < 17) continue;
                HidIo.Log("Areson ← " + HidIo.Hex(r, 17));
                if (Proto.Sum(r, 0, 17) != 0x55 || r[0] != 0x09 || r[1] != 0x04 || r[2] != 0 || r[6] > 10) continue;
                return Proto.Reading(r[6] * 10, r[7] != 0, "08 04 (nível em dezenas)");
            }
        }
        catch (Exception e) { HidIo.Log($"Areson: {e.Message}"); }
        return null;
    }
}

// ---------------------------------------------------------------------------------------------
// 4) Mouses em receptor Evision (VID 320F), como o Redragon K1NG M999.
//    Relatório 0x04 na coleção FF1C:0092: [04][seq lo][seq hi][1A][02][0 ...]
//    Resposta: [04][seq lo][seq hi][1A][..][00][00][..][%][estado], estado 1/2 = carregando.
// ---------------------------------------------------------------------------------------------
internal sealed class EvisionMouseProtocol : IProtocol
{
    public string Name => "Evision (mouse, comando 0x1A)";
    private static ushort _seq;

    public IEnumerable<Found> Scan(IReadOnlyList<HidCollection> all)
    {
        foreach (var g in Proto.ByReceiver(all, c => c.Vid == 0x320F && c.Is(0xFF1C, 0x0092)))
        {
            foreach (var c in g)
            {
                var r = Read(c);
                if (r is null) continue;
                yield return new Found(DeviceType.Mouse, Name, g.Key.Vid, g.Key.Pid, r);
                break;
            }
        }
    }

    private static BatteryReading? Read(HidCollection c)
    {
        using var s = HidIo.Open(c);
        if (s is null) return null;
        _seq = (ushort)(_seq % 0xFFFF + 1);
        var req = new byte[Math.Max(32, c.OutLen)];
        req[0] = 0x04; req[1] = (byte)_seq; req[2] = (byte)(_seq >> 8); req[3] = 0x1A; req[4] = 0x02;
        try
        {
            HidIo.Drain(s, c.InLen);
            HidIo.Log("Evision → " + HidIo.Hex(req, 12));
            s.Write(req);
            var end = DateTime.UtcNow.AddSeconds(1);
            while (DateTime.UtcNow < end)
            {
                var r = HidIo.Read(s, Math.Max(10, c.InLen), 100);
                if (r is null || r.Length < 10) continue;
                HidIo.Log("Evision ← " + HidIo.Hex(r, 12));
                if (r[0] != 0x04 || r[1] != req[1] || r[2] != req[2] || r[3] != 0x1A || r[5] != 0 || r[6] != 0) continue;
                if (r[8] > 100 || r[9] > 2) return null;
                return Proto.Reading(r[8], r[9] is 1 or 2, $"04 1A, estado {r[9]}");
            }
        }
        catch (Exception e) { HidIo.Log($"Evision: {e.Message}"); }
        return null;
    }
}

// ---------------------------------------------------------------------------------------------
// 5) Mouses em receptor Sinowealth (VID 258A), como Redragon M602-KS e M690 Pro.
//    Feature report 0x05 de 8 bytes na coleção FF00:0001: 05 80 = link (resposta [2] = 1),
//    05 90 = bateria (resposta [2] = 0x11, [3] = %).
// ---------------------------------------------------------------------------------------------
internal sealed class SinowealthMouseProtocol : IProtocol
{
    public string Name => "Sinowealth (mouse, feature 0x05)";

    public IEnumerable<Found> Scan(IReadOnlyList<HidCollection> all)
    {
        foreach (var g in Proto.ByReceiver(all, c => c.Vid == 0x258A && c.Is(0xFF00, 0x0001) && c.FeatLen == 8 && c.InLen == 0 && c.OutLen == 0))
        {
            foreach (var c in g)
            {
                var r = Read(c);
                if (r is null) continue;
                yield return new Found(DeviceType.Mouse, Name, g.Key.Vid, g.Key.Pid, r);
                break;
            }
        }
    }

    private static BatteryReading? Read(HidCollection c)
    {
        using var s = HidIo.Open(c);
        if (s is null) return null;
        try
        {
            var link = Query(s, 0x80);
            if (link is null || link[2] != 1) return null;
            var bat = Query(s, 0x90);
            if (bat is null || bat[2] != 0x11 || bat[3] > 100) return null;
            return Proto.Reading(bat[3], false, "05 90");
        }
        catch (Exception e) { HidIo.Log($"Sinowealth: {e.Message}"); return null; }
    }

    private static byte[]? Query(HidStream s, byte cmd)
    {
        var req = new byte[8];
        req[0] = 0x05; req[1] = cmd;
        HidIo.Log("Sinowealth → " + HidIo.Hex(req));
        s.SetFeature(req);
        Thread.Sleep(100);
        var r = new byte[8];
        r[0] = 0x05;
        s.GetFeature(r);
        HidIo.Log("Sinowealth ← " + HidIo.Hex(r));
        return r[0] == 0x05 && r[1] == cmd ? r : null;
    }
}

// ---------------------------------------------------------------------------------------------
// 6) Teclados em receptor Semico (VID 1A2C, dongle 8FFF), como o Redragon K524RGB-PRO, o Attack
//    Shark X98 e o AJAZZ AK820 Max Plus. Coleção FF02:0002 de 65 bytes (ID 0 + 64 bytes).
//    Pedido de status (só leitura): 00 AA 55 CC 33 0E 00 ...
//    Resposta: AA 55 CC 33 0E [%] [estado], estado 0 = teclado desligado, 1..3 = ligado.
//    O estado não diferencia "carregando" de "na bateria" (no X98 vem 1 nos dois casos).
// ---------------------------------------------------------------------------------------------
internal sealed class SemicoKeyboardProtocol : IProtocol
{
    public string Name => "Semico (teclado, AA 55 CC 33)";
    private static readonly byte[] Magic = [0xAA, 0x55, 0xCC, 0x33, 0x0E];

    private static bool IsChannel(HidCollection c) =>
        c.Vid == 0x1A2C && c.Is(0xFF02, 0x0002) && c.InLen >= 64 && c.OutLen >= 64;

    public IEnumerable<Found> Scan(IReadOnlyList<HidCollection> all)
    {
        // O dongle primeiro: com o cabo ligado só para carregar, quem responde é o dongle.
        foreach (var g in Proto.ByReceiver(all, IsChannel).OrderByDescending(g => g.Key.Pid == 0x8FFF))
        {
            foreach (var c in g)
            {
                var r = Read(c);
                if (r is null) continue;
                yield return new Found(DeviceType.Keyboard, Name, g.Key.Vid, g.Key.Pid, r);
                yield break;
            }
        }
    }

    private static BatteryReading? Read(HidCollection c)
    {
        using var s = HidIo.Open(c);
        if (s is null) return null;
        var req = new byte[c.OutLen];
        Magic.CopyTo(req, 1);  // req[0] = ID do relatório (0)
        try
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                HidIo.Drain(s, c.InLen);
                HidIo.Log("Semico → " + HidIo.Hex(req, 8));
                s.Write(req);
                var end = DateTime.UtcNow.AddMilliseconds(800);
                while (DateTime.UtcNow < end)
                {
                    var r = HidIo.Read(s, c.InLen, 200);
                    if (r is null) continue;
                    HidIo.Log("Semico ← " + HidIo.Hex(r, 10));
                    // Com ou sem o byte do ID do relatório na frente.
                    int o = r.Length > 1 && r[0] == 0x00 && r[1] == 0xAA ? 1 : 0;
                    if (r.Length < o + 7 || !r.AsSpan(o, 5).SequenceEqual(Magic)) continue;
                    int pct = r[o + 5], state = r[o + 6];
                    if (state == 0) { HidIo.Log("Semico: dongle diz que o teclado está desligado"); return null; }
                    if (state > 3 || pct > 100) return null;
                    return Proto.Reading(pct, false, $"AA 55 CC 33 0E, estado {state}");
                }
            }
        }
        catch (Exception e) { HidIo.Log($"Semico: {e.Message}"); }
        return null;
    }
}
