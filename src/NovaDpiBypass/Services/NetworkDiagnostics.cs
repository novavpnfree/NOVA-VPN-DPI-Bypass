using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using NovaDpiBypass.Models;

namespace NovaDpiBypass.Services;

public sealed class NetworkDiagnostics
{
    public async Task<ServiceProbeResult> ProbeAsync(
        ServiceDefinition service,
        CancellationToken cancellationToken)
    {
        var tasks = service.Domains.Select(domain => ProbeDomainAsync(domain, cancellationToken));
        var domainResults = await Task.WhenAll(tasks);
        return new ServiceProbeResult
        {
            Service = service.Name,
            Domains = domainResults
        };
    }

    private static async Task<DomainProbeResult> ProbeDomainAsync(
        string domain,
        CancellationToken cancellationToken)
    {
        var addresses = new List<string>();
        var dnsOk = false;
        string detail = "Проверка завершена.";

        try
        {
            var resolved = await Dns.GetHostAddressesAsync(domain, cancellationToken);
            addresses.AddRange(resolved.Select(address => address.ToString()).Distinct());
            dnsOk = addresses.Count > 0;
        }
        catch (Exception ex) when (ex is SocketException or OperationCanceledException)
        {
            detail = ex is OperationCanceledException
                ? "Проверка DNS отменена."
                : "Не удалось разрешить доменное имя.";
        }

        if (!dnsOk)
        {
            return new DomainProbeResult
            {
                Domain = domain,
                DnsOk = false,
                Addresses = addresses,
                Detail = detail
            };
        }

        var timer = Stopwatch.StartNew();
        try
        {
            using var handler = new SocketsHttpHandler
            {
                AllowAutoRedirect = true,
                ConnectTimeout = TimeSpan.FromSeconds(4)
            };
            using var client = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(6)
            };
            using var request = new HttpRequestMessage(HttpMethod.Get, $"https://{domain}/");
            request.Headers.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) NOVA-Network-Diagnostics/0.1");

            using var response = await client.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
            timer.Stop();

            var status = (int)response.StatusCode;
            return new DomainProbeResult
            {
                Domain = domain,
                DnsOk = true,
                Addresses = addresses,
                HttpResponded = true,
                HttpStatus = status,
                LatencyMs = timer.Elapsed.TotalMilliseconds,
                Detail = status < 500 ? $"HTTP {status}" : $"Сервер вернул HTTP {status}"
            };
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
        {
            timer.Stop();
            return new DomainProbeResult
            {
                Domain = domain,
                DnsOk = true,
                Addresses = addresses,
                HttpResponded = false,
                LatencyMs = timer.Elapsed.TotalMilliseconds,
                Detail = ex is TaskCanceledException
                    ? "HTTPS-подключение не ответило вовремя."
                    : "DNS работает, но HTTPS-соединение не установлено."
            };
        }
    }
}
