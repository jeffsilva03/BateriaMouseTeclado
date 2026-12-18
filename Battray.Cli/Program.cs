using System.Text;
using Battray.Providers;
using Battray.Redragon;

// Battray-cli.exe              lê a bateria do mouse e do teclado e sai
// Battray-cli.exe --diagnostico lista todos os dispositivos HID, tenta cada protocolo e
//                               salva tudo em battray-diagnostico.txt (para descobrir o chip)

if (args is ["--diagnostico"] or ["--diag"])
{
    Environment.SetEnvironmentVariable("BATTRAY_DEBUG", "1");
    RunDiagnostics();
    return;
}

IBatteryProvider[] providers =
[
    new RedragonProvider(DeviceType.Mouse, "Neva"),
    new BluetoothBatteryProvider("K524", "BT5.0 Keyboard"),
];

foreach (var provider in providers)
{
    var r = provider.ReadBattery();
    if (r is null)
    {
        Console.WriteLine($"{provider.Name}: não encontrado / sem resposta");
        continue;
    }
    string value = r.Percent is int p ? $"{p}%" : r.Detail ?? "?";
    Console.WriteLine($"{r.DeviceName}: {value} ({StatusText(r.Status)})  [{r.Detail}]");
}

static string StatusText(ChargeStatus s) => s switch
{
    ChargeStatus.Discharging => "descarregando",
    ChargeStatus.Charging => "carregando",
    ChargeStatus.Full => "carga completa",
    ChargeStatus.Error => "erro de carga",
    _ => "status desconhecido",
};

static void RunDiagnostics()
{
    var log = new StringBuilder();
    void Line(string s) { Console.WriteLine(s); log.AppendLine(s); }

    // As mensagens trocadas com os dispositivos também vão para o arquivo.
    var debug = new StringWriter();
    var stderr = Console.Error;
    Console.SetError(new TeeWriter(stderr, debug));

    Line($"Battray diagnóstico — {DateTime.Now:yyyy-MM-dd HH:mm}");
    Line($"Windows {Environment.OSVersion.Version}");
    Line("");
    Line("== Dispositivos HID ==");
    var all = HidCollection.All().OrderBy(c => c.Vid).ThenBy(c => c.Pid).ThenBy(c => c.Interface).ToList();
    foreach (var c in all) Line("  " + c);
    Line("");
    Line("== Tentativas de leitura ==");
    var found = Scanner.ScanAll();
    if (found.Count == 0) Line("  Nenhum protocolo conhecido respondeu.");
    foreach (var f in found)
        Line($"  {f.Type}: {f.Reading.Percent}% {f.Reading.Status} via {f.Protocol} em {f.Vid:X4}:{f.Pid:X4} [{f.Reading.Detail}]");

    Line("");
    Line("== Bluetooth (bateria que o Windows conhece) ==");
    var bt = BluetoothBatteryProvider.Enumerate();
    if (bt.Count == 0) Line("  Nenhum dispositivo Bluetooth com bateria.");
    foreach (var d in bt) Line($"  \"{d.Name}\" ({d.Kind}): {d.Percent}%  conectado={d.Connected}  {d.InstanceId}");

    Line("");
    Line("== Controles estilo DualShock 4 ==");
    var pads = Ds4BatteryReader.ReadAll(all);
    if (pads.Count == 0) Line("  Nenhum controle respondeu (veja as mensagens DS4 no fim do arquivo).");
    foreach (var p in pads) Line($"  \"{p.DeviceName}\": {p.Percent}% {p.Status} [{p.Detail}]");

    if (!found.Any(f => f.Type == DeviceType.Keyboard) && bt.Count == 0) Listen(all, Line);

    Console.SetError(stderr);
    log.AppendLine();
    log.AppendLine("== Mensagens trocadas ==");
    log.Append(debug);

    string path = Path.Combine(AppContext.BaseDirectory, "battray-diagnostico.txt");
    try
    {
        File.WriteAllText(path, log.ToString());
        Console.WriteLine();
        Console.WriteLine($"Relatório salvo em: {path}");
    }
    catch (Exception e) { Console.WriteLine($"Não consegui salvar o relatório: {e.Message}"); }
    Console.WriteLine("Pressione Enter para fechar.");
    Console.ReadLine();
}

// Escuta passiva: alguns teclados não respondem a pedidos, mas mandam o nível sozinhos de vez
// em quando. Aqui nada é enviado; só se lê o que chegar nas coleções do fabricante.
static void Listen(List<HidCollection> all, Action<string> line)
{
    var targets = all.Where(c => c.Vid is 0x1A2C or 0x3554 && c.Pid != 0xF5D5 && c.IsVendor && c.InLen > 0).ToList();
    if (targets.Count == 0) return;
    const int seconds = 25;
    line("");
    line($"== Escuta passiva ({seconds} s) ==");
    Console.WriteLine($">>> Agora DIGITE no teclado (qualquer coisa, num bloco de notas) por {seconds} segundos. <<<");
    Console.WriteLine(">>> No meio do tempo, desligue e ligue o teclado pela chave dele, se ele tiver uma. <<<");
    var end = DateTime.UtcNow.AddSeconds(seconds);
    var lockObj = new object();
    int count = 0;
    var threads = targets.Select(c => new Thread(() =>
    {
        HidSharp.HidStream? s = null;
        try { s = c.Device.Open(); }
        catch (Exception e) { lock (lockObj) line($"  não abriu {c.UsagePage:X4}:{c.Usage:X4}: {e.Message}"); return; }
        using (s)
        {
            var buf = new byte[c.InLen];
            while (DateTime.UtcNow < end)
            {
                s.ReadTimeout = 500;
                try
                {
                    int n = s.Read(buf, 0, buf.Length);
                    if (n <= 0) continue;
                    lock (lockObj)
                    {
                        if (count++ < 200)
                            line($"  {DateTime.Now:HH:mm:ss.fff} {c.Vid:X4}:{c.Pid:X4} {c.UsagePage:X4}:{c.Usage:X4} ← {BitConverter.ToString(buf, 0, Math.Min(n, 24)).Replace('-', ' ')}");
                    }
                }
                catch (TimeoutException) { }
                catch (Exception e) { lock (lockObj) line($"  erro em {c.UsagePage:X4}:{c.Usage:X4}: {e.Message}"); return; }
            }
        }
    }) { IsBackground = true }).ToList();
    threads.ForEach(t => t.Start());

    // No meio da escuta, com o teclado acordado (alguém digitando), tenta o pedido de status de novo.
    Thread.Sleep(10_000);
    Scanner.Invalidate();
    var again = Scanner.ScanAll().Where(f => f.Type == DeviceType.Keyboard).ToList();

    threads.ForEach(t => t.Join());
    line(count == 0 ? "  Nada chegou nas coleções do fabricante." : $"  {count} relatórios recebidos.");
    line(again.Count == 0 ? "  Segunda tentativa de leitura do teclado (digitando): sem resposta." :
        $"  Segunda tentativa: {again[0].Reading.Percent}% via {again[0].Protocol}");
}

sealed class TeeWriter(TextWriter a, TextWriter b) : TextWriter
{
    public override Encoding Encoding => a.Encoding;
    public override void Write(char value) { a.Write(value); b.Write(value); }
    public override void WriteLine(string? value) { a.WriteLine(value); b.WriteLine(value); }
}
