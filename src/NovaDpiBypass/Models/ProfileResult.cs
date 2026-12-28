namespace NovaDpiBypass.Models;

public sealed class ProfileResult
{
    public string Name { get; init; } = "";
    public string Arguments { get; init; } = "";
    public int Reachable { get; init; }
    public int Total { get; init; }
    public double AverageMs { get; init; }
    public bool IsDirect { get; init; }
    public string State { get; init; } = "";

    public string ServicesText => $"{Reachable}/{Total}";
    public string AverageText => AverageMs > 0 ? $"{AverageMs:0} мс" : "—";
}
