using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using NovaDpiBypass.Models;

namespace NovaDpiBypass.Services;

public sealed class ConnectionTester
{
    public async Task<IReadOnlyList<string>> DiscoverProfilesAsync(string executable, CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = executable,
            WorkingDirectory = Path.GetDirectoryName(executable)!,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        startInfo.ArgumentList.Add("--help");

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Не удалось прочитать параметры GoodbyeDPI.");
        var outputTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var errorTask = process.StandardError.ReadToEndAsync(cancellationToken);

        try
        {
            await process.WaitForExitAsync(cancellationToken).WaitAsync(TimeSpan.FromSeconds(4), cancellationToken);
        }
        catch (TimeoutException)
        {
            try { process.Kill(entireProcessTree: true); } catch { }
        }

        var help = (await outputTask) + Environment.NewLine + (await errorTask);
        var profiles = Regex.Matches(help, @"(?m)^\s*(-[5-9])(?:\s|$)")
            .Select(match => match.Groups[1].Value)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(value => value, StringComparer.Ordinal)
            .ToList();

        if (profiles.Count == 0)
        {
            // Older supported packages commonly expose the -5 and -6 presets.
            profiles.Add("-5");
            profiles.Add("-6");
        }

        return profiles;
    }

    public async Task<(bool Reachable, double Milliseconds, string Detail)> ProbeAsync(
        ServiceDefinition service,
        CancellationToken cancellationToken)
    {
        var timer = Stopwatch.StartNew();
        try
        {
            using var handler = new SocketsHttpHandler
            {
                AllowAutoRedirect = true,
                ConnectTimeout = TimeSpan.FromSeconds(4),
                PooledConnectionLifetime = TimeSpan.Zero
            };
            using var client = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(6)
            };
            using var request = new HttpRequestMessage(HttpMethod.Get, service.TestUrl);
            request.Headers.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) NOVA-DPI/0.1");
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            timer.Stop();

            var status = (int)response.StatusCode;
            var reachable = status is >= 200 and < 500;
            return (reachable, timer.Elapsed.TotalMilliseconds, $"HTTP {status}");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
        {
            timer.Stop();
            var detail = ex is TaskCanceledException ? "тайм-аут" : "соединение не установлено";
            return (false, timer.Elapsed.TotalMilliseconds, detail);
        }
    }

    public Process StartProfile(string executable, string? profile, string blacklistPath)
    {
        var info = new ProcessStartInfo
        {
            FileName = executable,
            WorkingDirectory = Path.GetDirectoryName(executable)!,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        if (!string.IsNullOrWhiteSpace(profile))
            info.ArgumentList.Add(profile);

        info.ArgumentList.Add("--blacklist");
        info.ArgumentList.Add(blacklistPath);

        return Process.Start(info)
            ?? throw new InvalidOperationException("Не удалось запустить GoodbyeDPI.");
    }

    public static void StopProcess(Process? process)
    {
        if (process is null) return;
        try
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException) { }
        catch (System.ComponentModel.Win32Exception) { }
        finally
        {
            process.Dispose();
        }
    }
}
