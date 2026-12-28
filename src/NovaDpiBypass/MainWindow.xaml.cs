using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using NovaDpiBypass.Models;
using NovaDpiBypass.Services;

namespace NovaDpiBypass;

public partial class MainWindow : Window
{
    private readonly NetworkDiagnostics _diagnostics = new();
    private readonly ObservableCollection<ServiceProbeResult> _results = [];
    private NetworkReport? _lastReport;
    private bool _isRunning;

    public MainWindow()
    {
        InitializeComponent();
        ResultsGrid.ItemsSource = _results;
        AppendLog("NOVA VPN DPI BYPASS запущен.");
        AppendLog("Режим: проверка DNS и HTTPS выбранных доменов.");
        AppendLog("Сетевые фильтры и параметры системы не изменяются.");
    }

    private void ProviderCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (CustomProviderBox is null || ProviderCombo.SelectedItem is not ComboBoxItem item)
            return;

        CustomProviderBox.Visibility = string.Equals(item.Content?.ToString(), "Другой", StringComparison.Ordinal)
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private string GetProviderName()
    {
        if (ProviderCombo.SelectedItem is not ComboBoxItem item)
            return "Не выбран";

        var value = item.Content?.ToString() ?? "Не выбран";
        if (value == "Другой")
            return string.IsNullOrWhiteSpace(CustomProviderBox.Text)
                ? "Другой провайдер"
                : CustomProviderBox.Text.Trim();

        return value;
    }

    private List<ServiceDefinition> GetSelectedServices()
    {
        var selected = new List<ServiceDefinition>();
        AddIfChecked(YouTubeCheck, "youtube", selected);
        AddIfChecked(TelegramCheck, "telegram", selected);
        AddIfChecked(DiscordCheck, "discord", selected);
        AddIfChecked(GoogleCheck, "google", selected);
        AddIfChecked(WhatsAppCheck, "whatsapp", selected);
        AddIfChecked(TikTokCheck, "tiktok", selected);
        AddIfChecked(RobloxCheck, "roblox", selected);
        AddIfChecked(SteamCheck, "steam", selected);
        return selected;
    }

    private static void AddIfChecked(CheckBox checkBox, string id, ICollection<ServiceDefinition> target)
    {
        if (checkBox.IsChecked != true)
            return;

        var service = ServiceCatalog.All.FirstOrDefault(item => item.Id == id);
        if (service is not null)
            target.Add(service);
    }

    private async void RunChecksButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isRunning)
            return;

        var selected = GetSelectedServices();
        if (selected.Count == 0)
        {
            MessageBox.Show(this, "Выбери хотя бы один сервис.", "NOVA VPN",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        _isRunning = true;
        RunChecksButton.IsEnabled = false;
        ExportButton.IsEnabled = false;
        _results.Clear();
        ProgressBar.Value = 0;
        ProgressText.Text = "0%";
        SummaryText.Text = "Проверяются DNS и HTTPS домены выбранных сервисов…";
        var provider = GetProviderName();
        AppendLog($"Провайдер для отчёта: {provider}");
        AppendLog($"Выбрано сервисов: {selected.Count}");

        var reportResults = new List<ServiceProbeResult>();
        try
        {
            for (var index = 0; index < selected.Count; index++)
            {
                var service = selected[index];
                StatusText.Text = $"Проверяю {service.Name}: {service.Domains.Count} доменов…";
                AppendLog($"Проверка {service.Name}: {string.Join(", ", service.Domains)}");

                var result = await _diagnostics.ProbeAsync(service, CancellationToken.None);
                reportResults.Add(result);
                _results.Add(result);

                AppendLog($"{service.Name}: DNS {result.DnsText}; HTTPS {result.HttpText}; среднее время {result.LatencyText}");

                var percent = (index + 1d) / selected.Count * 100d;
                ProgressBar.Value = percent;
                ProgressText.Text = $"{percent:0}%";
            }

            var allDomains = reportResults.SelectMany(item => item.Domains).ToList();
            var dnsGood = allDomains.Count(item => item.DnsOk);
            var httpsGood = allDomains.Count(item => item.HttpResponded && item.HttpStatus is >= 200 and < 500);
            var average = allDomains.Where(item => item.LatencyMs.HasValue)
                .Select(item => item.LatencyMs!.Value)
                .DefaultIfEmpty()
                .Average();

            SummaryText.Text = $"DNS: {dnsGood}/{allDomains.Count} · HTTPS: {httpsGood}/{allDomains.Count}" +
                               (average > 0 ? $" · Среднее время: {average:0} мс" : "");
            StatusText.Text = "Проверка завершена.";
            AppendLog("Диагностика завершена.");

            _lastReport = new NetworkReport
            {
                App = "NOVA VPN DPI BYPASS",
                Version = "0.1.0",
                Provider = provider,
                CheckedAt = DateTimeOffset.Now,
                Results = reportResults
            };
            ExportButton.IsEnabled = true;
        }
        catch (Exception ex)
        {
            StatusText.Text = "Проверка завершилась с ошибкой.";
            SummaryText.Text = ex.Message;
            AppendLog("Ошибка: " + ex.Message);
            MessageBox.Show(this, ex.Message, "Ошибка NOVA VPN",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _isRunning = false;
            RunChecksButton.IsEnabled = true;
        }
    }

    private void ExportButton_Click(object sender, RoutedEventArgs e)
    {
        if (_lastReport is null)
            return;

        var dialog = new SaveFileDialog
        {
            Title = "Сохранить отчёт NOVA",
            FileName = "NOVA-NETWORK-REPORT.json",
            DefaultExt = ".json",
            Filter = "JSON report (*.json)|*.json|Text report (*.txt)|*.txt"
        };

        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            var json = JsonSerializer.Serialize(_lastReport, new JsonSerializerOptions
            {
                WriteIndented = true
            });
            File.WriteAllText(dialog.FileName, json, new UTF8Encoding(false));
            AppendLog("Отчёт сохранён: " + dialog.FileName);
            MessageBox.Show(this, "Отчёт сохранён.", "NOVA VPN",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Не удалось сохранить отчёт: " + ex.Message,
                "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void AppendLog(string message)
    {
        LogBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
        LogBox.ScrollToEnd();
    }
}

public sealed class NetworkReport
{
    public string App { get; init; } = "";
    public string Version { get; init; } = "";
    public string Provider { get; init; } = "";
    public DateTimeOffset CheckedAt { get; init; }
    public IReadOnlyList<ServiceProbeResult> Results { get; init; } = [];
}
