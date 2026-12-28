namespace NovaDpiBypass.Models;

public sealed class DomainProbeResult
{
    public string Domain { get; init; } = "";
    public bool DnsOk { get; init; }
    public IReadOnlyList<string> Addresses { get; init; } = [];
    public bool HttpResponded { get; init; }
    public int? HttpStatus { get; init; }
    public double? LatencyMs { get; init; }
    public string Detail { get; init; } = "";
}

public sealed class ServiceProbeResult
{
    public string Service { get; init; } = "";
    public IReadOnlyList<DomainProbeResult> Domains { get; init; } = [];
    public int DnsPassed => Domains.Count(item => item.DnsOk);
    public int HttpPassed => Domains.Count(item => item.HttpResponded && item.HttpStatus is >= 200 and < 500);
    public string DomainsText => string.Join(", ", Domains.Select(item => item.Domain));
    public string DnsText => $"{DnsPassed}/{Domains.Count}";
    public string HttpText => $"{HttpPassed}/{Domains.Count}";
    public double? AverageMs
    {
        get
        {
            var values = Domains.Where(item => item.LatencyMs.HasValue)
                .Select(item => item.LatencyMs!.Value).ToArray();
            return values.Length == 0 ? null : values.Average();
        }
    }
    public string LatencyText => AverageMs is null ? "—" : $"{AverageMs.Value:0} мс";
    public string StateText => HttpPassed == Domains.Count && Domains.Count > 0
        ? "Все домены отвечают"
        : HttpPassed > 0 ? "Частично доступны" : "Есть проблемы";
}
