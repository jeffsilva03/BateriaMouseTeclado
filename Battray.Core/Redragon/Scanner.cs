using Battray.Providers;

namespace Battray.Redragon;

/// <summary>
/// Procura, em todos os receptores conectados, um mouse e um teclado que respondam a algum dos
/// protocolos conhecidos de chips usados pela Redragon. Os dois ícones da bandeja consultam ao
/// mesmo tempo; o resultado fica guardado por alguns segundos para não perguntar duas vezes.
/// </summary>
public static class Scanner
{
    internal static readonly IProtocol[] Protocols =
    [
        new SemicoKeyboardProtocol(),
        new ByKeyboardProtocol(),
        new CompxMouseProtocol(),
        new AresonMouseProtocol(),
        new EvisionMouseProtocol(),
        new SinowealthMouseProtocol(),
    ];

    private static readonly object Gate = new();
    private static List<Found>? _cache;
    private static DateTime _cacheTime;

    public static List<Found> ScanAll()
    {
        lock (Gate)
        {
            if (_cache is not null && DateTime.UtcNow - _cacheTime < TimeSpan.FromSeconds(3)) return _cache;
            var all = HidCollection.All();
            var found = new List<Found>();
            foreach (var p in Protocols)
            {
                try { found.AddRange(p.Scan(all)); }
                catch (Exception e) { HidIo.Log($"{p.Name}: {e.Message}"); }
            }
            _cache = found;
            _cacheTime = DateTime.UtcNow;
            return found;
        }
    }

    /// <summary>Esquece o último resultado (o usuário pediu "Atualizar agora").</summary>
    public static void Invalidate()
    {
        lock (Gate) _cache = null;
    }

    public static string ProtocolNames => string.Join(", ", Protocols.Select(p => p.Name));
}

/// <summary>Bateria do primeiro mouse (ou teclado) Redragon encontrado.</summary>
public sealed class RedragonProvider(DeviceType type, string name) : IBatteryProvider
{
    public string Name => name;
    public DeviceType Type => type;

    // O mouse dorme depois de um tempo parado e o receptor para de responder. Nesse caso
    // repete a última leitura boa por até 30 min, em vez de deixar o ícone cinza.
    private static readonly TimeSpan KeepLast = TimeSpan.FromMinutes(30);
    private BatteryReading? _last;
    private DateTime _lastTime;

    public BatteryReading? ReadBattery()
    {
        var f = Scanner.ScanAll().FirstOrDefault(x => x.Type == type);
        if (f is not null)
        {
            _last = f.Reading with { DeviceName = name };
            _lastTime = DateTime.UtcNow;
            return _last;
        }
        if (_last is not null && DateTime.UtcNow - _lastTime < KeepLast)
            return _last with { Detail = "dormindo, última leitura" };
        return null;
    }
}
