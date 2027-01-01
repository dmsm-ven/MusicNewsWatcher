using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MusicNewsWatcher.ApiClient;
using MusicNewsWatcher.Core.Models.Dtos;
using System.Collections.ObjectModel;

namespace MusicNewsWatcher.Desktop.ViewModels.Windows;

public partial class ProviderLogsDashboardWindowViewModel(MusicNewsWatcherApiClient apiClient) : ObservableObject
{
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

    partial void OnSelectedProviderChanged(MusicProviderDto? value)
    {
        if (value is not null)
        {
            _ = LoadLogsAsync(value);
        }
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
            {
                Providers.Add(provider);
            }

            SelectedProvider = Providers.FirstOrDefault();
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

    [RelayCommand]
    private async Task Refresh()
    {
        if (SelectedProvider is not null)
        {
            await LoadLogsAsync(SelectedProvider);
        }
    }

    private async Task LoadLogsAsync(MusicProviderDto provider)
    {
        IsLoading = true;
        ErrorMessage = null;

        try
        {
            var result = await apiClient.GetProviderLogsAsync(provider.MusicProviderId, limit: 500);
            Logs.Clear();

            foreach (var entry in result)
            {
                Logs.Add(new ProviderLogItem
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
                });
            }
        }
        catch (Exception ex)
        {
            Logs.Clear();
            ErrorMessage = $"Не удалось загрузить журнал: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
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
