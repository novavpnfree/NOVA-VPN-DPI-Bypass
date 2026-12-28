namespace NovaDpiBypass.Models;

public sealed class ServiceProbeResult
{
    public string Service { get; init; } = "";
    public string Host { get; init; } = "";
    public bool DnsOk { get; init; }
    public IReadOnlyList<string> Addresses { get; init; } = [];
    public bool HttpResponded { get; init; }
    public int? HttpStatus { get; init; }
    public double? LatencyMs { get; init; }
    public string Detail { get; init; } = "";
    public DateTimeOffset CheckedAt { get; init; } = DateTimeOffset.Now;

    public string DnsText => DnsOk ? $"{Addresses.Count} IP" : "Ошибка DNS";
    public string HttpText => HttpStatus is null ? "—" : $"HTTP {HttpStatus}";
    public string LatencyText => LatencyMs is null ? "—" : $"{LatencyMs.Value:0} мс";
    public string StateText => HttpResponded ? "Ответ получен" : "Нет ответа";
}
