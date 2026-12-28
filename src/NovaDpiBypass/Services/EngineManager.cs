using System.IO.Compression;
using System.Net.Http.Headers;
using System.Text.Json;

namespace NovaDpiBypass.Services;

public sealed class EngineManager
{
    private static readonly Uri ReleasesApi = new("https://api.github.com/repos/ValdikSS/GoodbyeDPI/releases?per_page=10");
    private readonly HttpClient _http = new();
    public string EngineRoot { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "NOVA VPN DPI BYPASS", "engine");

    public EngineManager()
    {
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("NOVA-VPN-DPI-BYPASS/0.1.0");
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        _http.Timeout = TimeSpan.FromMinutes(3);
    }

    public string? FindExecutable()
    {
        if (!Directory.Exists(EngineRoot)) return null;
        var candidates = Directory.GetFiles(EngineRoot, "goodbyedpi.exe", SearchOption.AllDirectories);
        return candidates
            .OrderByDescending(path => path.Contains("x86_64", StringComparison.OrdinalIgnoreCase) ||
                                       path.Contains("x64", StringComparison.OrdinalIgnoreCase))
            .FirstOrDefault();
    }

    public async Task<(string Executable, string Version)> DownloadLatestAsync(
        IProgress<string>? progress,
        CancellationToken cancellationToken)
    {
        progress?.Report("Проверяю официальный репозиторий GoodbyeDPI…");
        using var response = await _http.GetAsync(ReleasesApi, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        JsonElement selectedRelease = default;
        JsonElement selectedAsset = default;
        var found = false;

        foreach (var release in document.RootElement.EnumerateArray())
        {
            if (!release.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array)
                continue;

            var releaseAssets = assets.EnumerateArray()
                .Where(asset =>
                {
                    var name = asset.GetProperty("name").GetString() ?? "";
                    return name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) &&
                           name.Contains("goodbyedpi", StringComparison.OrdinalIgnoreCase) &&
                           asset.TryGetProperty("browser_download_url", out _);
                })
                .OrderBy(asset =>
                {
                    var name = asset.GetProperty("name").GetString() ?? "";
                    return name.EndsWith("-2.zip", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
                })
                .ToArray();

            if (releaseAssets.Length == 0) continue;
            selectedRelease = release;
            selectedAsset = releaseAssets[0];
            found = true;
            break;
        }

        if (!found)
            throw new InvalidOperationException("Не удалось найти ZIP-архив GoodbyeDPI в официальных релизах.");

        var version = selectedRelease.TryGetProperty("tag_name", out var tag)
            ? tag.GetString() ?? "unknown"
            : "unknown";
        var assetUrl = selectedAsset.GetProperty("browser_download_url").GetString();
        if (string.IsNullOrWhiteSpace(assetUrl))
            throw new InvalidOperationException("В релизе отсутствует ссылка на ZIP-архив.");

        Directory.CreateDirectory(EngineRoot);
        var zipPath = Path.Combine(EngineRoot, "goodbyedpi-engine.zip");
        progress?.Report($"Скачиваю официальный GoodbyeDPI {version}…");

        using (var download = await _http.GetAsync(assetUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken))
        {
            download.EnsureSuccessStatusCode();
            await using var output = File.Create(zipPath);
            await download.Content.CopyToAsync(output, cancellationToken);
        }

        progress?.Report("Распаковываю движок…");
        var extraction = Path.Combine(EngineRoot, "package");
        if (Directory.Exists(extraction)) Directory.Delete(extraction, recursive: true);
        ZipFile.ExtractToDirectory(zipPath, extraction, overwriteFiles: true);

        var executable = Directory.GetFiles(extraction, "goodbyedpi.exe", SearchOption.AllDirectories)
            .OrderByDescending(path => path.Contains("x86_64", StringComparison.OrdinalIgnoreCase) ||
                                       path.Contains("x64", StringComparison.OrdinalIgnoreCase))
            .FirstOrDefault();

        if (executable is null)
            throw new InvalidOperationException("В архиве не найден goodbyedpi.exe.");

        progress?.Report($"Готово: GoodbyeDPI {version}");
        return (executable, version);
    }
}
