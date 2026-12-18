namespace Battray.Providers;

public enum ChargeStatus
{
    Unknown,
    Discharging,
    Charging,
    Full,
    Error,
}

/// <summary>Resultado de uma leitura de bateria.</summary>
public sealed record BatteryReading(string DeviceName, int? Percent, ChargeStatus Status, string? Detail = null);

/// <summary>Um módulo que sabe ler a bateria de um tipo de dispositivo.</summary>
public interface IBatteryProvider
{
    /// <summary>Nome amigável do dispositivo (ex.: "Superlight 2").</summary>
    string Name { get; }

    /// <summary>Lê a bateria. Retorna null se o dispositivo não foi encontrado ou não respondeu.</summary>
    BatteryReading? ReadBattery();
}
