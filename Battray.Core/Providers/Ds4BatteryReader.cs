using Battray.Redragon;
using HidSharp;

namespace Battray.Providers;

/// <summary>
/// Controles no padrão DualShock 4 (o original da Sony e os clones "Wireless Controller").
/// O Windows não mostra a bateria deles, mas o próprio controle manda o nível dentro do
/// relatório de entrada, junto com os botões:
///
///   - Pelo Bluetooth ele começa mandando o relatório curto 0x01, sem bateria. Pedir o
///     feature report 0x05 (calibração, só leitura) faz ele passar para o relatório completo 0x11.
///   - No 0x11 (Bluetooth) o byte de bateria fica na posição 32; no 0x01 completo (cabo USB), na 30.
///   - Nesse byte: 4 bits de baixo = nível (0..10 na bateria, 0..11 no cabo, 11 = cheio);
///     bit 0x10 = cabo ligado.
///
/// Os clones nem sempre usam o ID da Sony (054C), então também vale qualquer gamepad que
/// se chame "Wireless Controller". Nada é escrito no controle além do pedido de leitura.
/// </summary>
public static class Ds4BatteryReader
{
    private static readonly int[] SonyPids = [0x05C4, 0x09CC, 0x0BA0];

    private static bool IsCandidate(HidCollection c) =>
        c.Is(0x0001, 0x0005) && c.InLen >= 10 &&
        ((c.Vid == 0x054C && SonyPids.Contains(c.Pid)) ||
         c.Product.Contains("Wireless Controller", StringComparison.OrdinalIgnoreCase));

    public static List<BatteryReading> ReadAll(List<HidCollection>? all = null)
    {
        all ??= HidCollection.All();
        var list = new List<BatteryReading>();
        foreach (var c in all.Where(IsCandidate))
        {
            var r = Read(c);
            if (r is not null) list.Add(r);
        }
        return list;
    }

    private static BatteryReading? Read(HidCollection c)
    {
        using var s = HidIo.Open(c);
        if (s is null) return null;
        HidIo.Log($"DS4: {c}");
        try
        {
            // Pede a calibração para sair do modo curto (no Bluetooth é a 0x05; no cabo, a 0x02).
            foreach (byte id in new byte[] { 0x05, 0x02 })
            {
                if (c.FeatLen <= 0) break;
                var f = new byte[c.FeatLen];
                f[0] = id;
                try { s.GetFeature(f); HidIo.Log($"DS4 feature 0x{id:X2} ← {HidIo.Hex(f, 12)}"); break; }
                catch (Exception e) { HidIo.Log($"DS4 feature 0x{id:X2}: {e.Message}"); }
            }

            var end = DateTime.UtcNow.AddMilliseconds(1500);
            int shown = 0;
            while (DateTime.UtcNow < end)
            {
                var r = HidIo.Read(s, c.InLen, 300);
                if (r is null) continue;
                if (shown++ < 3) HidIo.Log($"DS4 ← ({r.Length}) {HidIo.Hex(r, 40)}");
                int at = r[0] switch
                {
                    0x11 when r.Length > 32 => 32,
                    // 0x01 só traz bateria no cabo (relatório de 64 bytes); no Bluetooth ele é o curto.
                    0x01 when r.Length > 30 && c.InLen <= 64 => 30,
                    _ => -1,
                };
                if (at < 0) continue;
                int raw = r[at];
                int level = raw & 0x0F;
                bool cable = (raw & 0x10) != 0;
                if (level > 11) continue;
                int pct = Math.Min(100, level * 10);
                var status = cable ? (level >= 11 ? ChargeStatus.Full : ChargeStatus.Charging) : ChargeStatus.Discharging;
                string name = c.Product.Length > 0 ? c.Product : "Controle";
                return new BatteryReading(name, pct, status, $"DS4 0x{r[0]:X2}, byte 0x{raw:X2}");
            }
        }
        catch (Exception e) { HidIo.Log($"DS4: {e.Message}"); }
        return null;
    }
}
