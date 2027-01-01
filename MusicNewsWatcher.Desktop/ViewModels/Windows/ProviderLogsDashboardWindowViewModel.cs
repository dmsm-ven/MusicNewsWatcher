using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MusicNewsWatcher.ApiClient;
using MusicNewsWatcher.Core.Models.Dtos;
using System.Collections.ObjectModel;
using System.Windows.Threading;

namespace MusicNewsWatcher.Desktop.ViewModels.Windows;

public partial class ProviderLogsDashboardWindowViewModel : ObservableObject, IDisposable
{
    private readonly MusicNewsWatcherApiClient apiClient;
    private readonly DispatcherTimer refreshTimer;
    private bool isRefreshing;

    [ObservableProperty]
    private ObservableCollection<MusicProviderDto> providers = new();

    [ObservableProperty]
    private MusicProviderDto? selectedProvider;

    [ObservableProperty]
    private ObservableCollection<ProviderLogItem> logs = new();

    [ObservableProperty]
    private bool isLoading;

    [ObservableProperty]
    private string? errorMessage;

    public ProviderLogsDashboardWindowViewModel(MusicNewsWatcherApiClient apiClient)
    {
        this.apiClient = apiClient;
        refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        refreshTimer.Tick += async (_, _) => await RefreshLogsAsync();
    }

    partial void OnSelectedProviderChanged(MusicProviderDto? value)
    {
        if (value is not null)
            _ = LoadLogsAsync(value);
    }

    [RelayCommand]
    private async Task Loaded()
    {
        IsLoading = true;
        ErrorMessage = null;
        try
        {
            var result = await apiClient.GetProvidersAsync();
            Providers.Clear();
            foreach (var provider in result)
                Providers.Add(provider);

            SelectedProvider = Providers.FirstOrDefault();
            refreshTimer.Start();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Не удалось загрузить список провайдеров: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private Task RefreshLogsAsync()
    {
        return SelectedProvider is null ? Task.CompletedTask : LoadLogsAsync(SelectedProvider);
    }

    private async Task LoadLogsAsync(MusicProviderDto provider)
    {
        if (isRefreshing) return;
        isRefreshing = true;
        try
        {
            var result = await apiClient.GetProviderLogsAsync(provider.MusicProviderId, limit: 500);
            // Не обновляем уже выбранного провайдера, если пользователь успел переключиться во время запроса.
            if (SelectedProvider?.MusicProviderId != provider.MusicProviderId) return;

            var updated = result.Select(entry => new ProviderLogItem
            {
                Timestamp = entry.TimestampUtc.ToLocalTime(),
                Level = entry.Level switch
                {
                    "Information" => "Успешно",
                    "Warning" => "Предупреждение",
                    "Error" => "Ошибка",
                    _ => entry.Level
                },
                ArtistName = entry.ArtistName,
                Message = entry.Message,
                Uri = entry.Uri,
                HttpStatusCode = entry.HttpStatusCode
            }).ToArray();

            Logs.Clear();
            foreach (var entry in updated)
                Logs.Add(entry);

            ErrorMessage = null;
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Не удалось обновить журнал: {ex.Message}";
        }
        finally
        {
            isRefreshing = false;
            IsLoading = false;
        }
    }

    public void Dispose()
    {
        refreshTimer.Stop();
        refreshTimer.Tick -= async (_, _) => await RefreshLogsAsync();
    }
}

public sealed class ProviderLogItem
{
    public DateTime Timestamp { get; init; }
    public string Level { get; init; } = string.Empty;
    public string ArtistName { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
    public string Uri { get; init; } = string.Empty;
    public int? HttpStatusCode { get; init; }
}
