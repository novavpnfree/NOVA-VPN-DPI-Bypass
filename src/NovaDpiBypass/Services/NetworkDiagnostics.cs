using System.Diagnostics;
using System.Net;
using System.Net.Http;
using NovaDpiBypass.Models;

namespace NovaDpiBypass.Services;

public sealed class NetworkDiagnostics
{
    public async Task<ServiceProbeResult> ProbeAsync(
        ServiceDefinition service,
        CancellationToken cancellationToken)
    {
        var uri = new Uri(service.TestUrl);
        var addresses = new List<string>();
        var dnsOk = false;
        string detail = "Проверка завершена.";
        
        try
        {
            var resolved = await Dns.GetHostAddressesAsync(uri.DnsSafeHost, cancellationToken);
            addresses.AddRange(resolved.Select(address => address.ToString()).Distinct());
            dnsOk = addresses.Count > 0;
        }
        catch (Exception ex) when (ex is SocketException or OperationCanceledException)
        {
            detail = ex is OperationCanceledException ? "Проверка отменена." : "Не удалось разрешить доменное имя через DNS.";
        }

        var timer = Stopwatch.StartNew();
        bool responded = false;
        int? statusCode = null;
        double? latency = null;

        if (dnsOk)
        {
            try
            {
                using var handler = new SocketsHttpHandler
                {
                    AllowAutoRedirect = true,
                    ConnectTimeout = TimeSpan.FromSeconds(5)
                };
                using var client = new HttpClient(handler)
                {
                    Timeout = TimeSpan.FromSeconds(8)
                };
                using var request = new HttpRequestMessage(HttpMethod.Get, service.TestUrl);
                request.Headers.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) NOVA-Network-Diagnostics/0.1");

                using var response = await client.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead,
                    cancellationToken);

                timer.Stop();
                responded = true;
                statusCode = (int)response.StatusCode;
                latency = timer.Elapsed.TotalMilliseconds;
                detail = statusCode < 500
                    ? "DNS и HTTPS отвечают."
                    : "HTTPS-сервер ответил ошибкой 5xx.";
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
            {
                timer.Stop();
                latency = timer.Elapsed.TotalMilliseconds;
                detail = ex is TaskCanceledException
                    ? "HTTPS-подключение не ответило вовремя."
                    : "DNS работает, но HTTPS-соединение не установлено.";
            }
        }

        return new ServiceProbeResult
        {
            Service = service.Name,
            Host = uri.DnsSafeHost,
            DnsOk = dnsOk,
            Addresses = addresses,
            HttpResponded = responded,
            HttpStatus = statusCode,
            LatencyMs = latency,
            Detail = detail,
            CheckedAt = DateTimeOffset.Now
        };
    }
}
