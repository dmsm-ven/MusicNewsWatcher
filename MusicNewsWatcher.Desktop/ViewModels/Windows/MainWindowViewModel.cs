using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Options;
using MusicNewsWatcher.ApiClient;
using MusicNewsWatcher.Core.Models.Dtos;
using MusicNewsWatcher.Desktop.Infrastructure.Helpers;
using MusicNewsWatcher.Desktop.Interfaces;
using MusicNewsWatcher.Desktop.Models;
using MusicNewsWatcher.Desktop.Models.WeakReferenceMessages;
using MusicNewsWatcher.Desktop.ViewModels.Items;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Threading;

namespace MusicNewsWatcher.Desktop.ViewModels.Windows;

public partial class MainWindowViewModel : ObservableObject,
    IRecipient<ProviderChangedMessage>,
    IRecipient<ArtistChangedMessage>,
    IRecipient<AlbumChangedMessage>
{
    private readonly MusicNewsWatcherApiClient apiClient;
    private readonly IToastsNotifier toasts;
    private readonly IDialogWindowService dialogWindowService;
    private readonly IOptions<MusicDownloadFolderOptions> options;
    private readonly Func<MusicProviderDto, MusicProviderViewModel> providerVmFactory;
    private readonly DispatcherTimer crawlerStatusTimer;
    private bool isCheckingCrawlerStatus;

    [ObservableProperty]
    private bool isLoading = true;

    [ObservableProperty]
    private MusicProviderViewModel? selectedMusicProvider;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddArtistCommand))]
    private ObservableCollection<MusicProviderViewModel> musicProviders = new();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RunCrawlerCommand))]
    private bool isCrawlerRunning;

    public bool HasSelectedProvider => SelectedMusicProvider != null;

    public MainWindowViewModel(MusicNewsWatcherApiClient apiClient,
        IToastsNotifier toasts,
        IDialogWindowService dialogWindowService,
        IOptions<MusicDownloadFolderOptions> options,
        Func<MusicProviderDto, MusicProviderViewModel> providerVmFactory)
    {
        this.apiClient = apiClient;
        this.toasts = toasts;
        this.dialogWindowService = dialogWindowService;
        this.options = options;
        this.providerVmFactory = providerVmFactory;

        crawlerStatusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        crawlerStatusTimer.Tick += OnCrawlerStatusTimerTick;

        WeakReferenceMessenger.Default.Register<ProviderChangedMessage>(this);
        WeakReferenceMessenger.Default.Register<ArtistChangedMessage>(this);
        WeakReferenceMessenger.Default.Register<AlbumChangedMessage>(this);
    }

    [RelayCommand]
    private async Task AddArtist()
    {
        if (SelectedMusicProvider == null) return;
        dialogWindowService.ShowNewArtistWindow(SelectedMusicProvider);
        await SelectedMusicProvider.ReloadArtistsAsync();
    }

    [RelayCommand]
    private void OpenDownloadsFolder()
    {
        if (Directory.Exists(options.Value.MusicDownloadFolder))
            FileBrowserHelper.OpenFolderInFileBrowser(options.Value.MusicDownloadFolder);
    }

    [RelayCommand]
    private async Task Loaded()
    {
        await CheckUpdatesAll();
        await RefreshCrawlerStatusAsync();
        crawlerStatusTimer.Start();
    }

    private bool CanRunCrawler() => !IsCrawlerRunning;

    [RelayCommand(CanExecute = nameof(CanRunCrawler))]
    private async Task RunCrawler()
    {
        IsCrawlerRunning = true;
        try
        {
            bool started = await apiClient.RunCrawlerAsync();
            if (started)
                toasts.ShowSuccess("Переобход музыкальных провайдеров запущен.");
            else
                toasts.ShowInformation("Переобход уже выполняется.");

            await RefreshCrawlerStatusAsync();
        }
        catch (Exception ex)
        {
            toasts.ShowError($"Не удалось запустить переобход: {ex.Message}");
            // Keep the command disabled until the server confirms that the crawler is idle.
        }
    }

    private async void OnCrawlerStatusTimerTick(object? sender, EventArgs e)
    {
        await RefreshCrawlerStatusAsync();
    }

    private async Task RefreshCrawlerStatusAsync()
    {
        if (isCheckingCrawlerStatus) return;
        isCheckingCrawlerStatus = true;
        try
        {
            IsCrawlerRunning = await apiClient.GetCrawlerStatusAsync();
        }
        catch
        {
            // Preserve the last known state if the API is temporarily unavailable.
        }
        finally
        {
            isCheckingCrawlerStatus = false;
        }
    }

    [RelayCommand]
    private async Task CheckUpdatesAll()
    {
        SelectedMusicProvider = null;
        MusicProviders.Clear();
        IsLoading = true;
        try
        {
            var providers = await apiClient.GetProvidersAsync();
            foreach (var providerDto in providers)
                MusicProviders.Add(providerVmFactory(providerDto));
        }
        catch (Exception ex)
        {
            toasts.ShowError($"Не удалось получить список провайдеров: {ex.Message}");
        }
        finally
        {
            IsLoading = false;
        }

        if (MusicProviders.Any())
        {
            SelectedMusicProvider = MusicProviders.Last();
            SelectedMusicProvider.IsActiveProvider = true;
        }
    }

    [RelayCommand]
    private void OpenFilesDownloadHistory() => dialogWindowService.ShowDownloadHistoryWindow();

    [RelayCommand]
    private void OpenProviderLogsDashboard() => dialogWindowService.ShowProviderLogsDashboardWindow();

    public void Receive(AlbumChangedMessage message)
    {
        SelectedMusicProvider!.SelectedArtist!.SelectedAlbum = message.album;
        foreach (var album in SelectedMusicProvider.SelectedArtist.Albums)
            album.IsActiveAlbum = album == message.album ? message.album.IsActiveAlbum : false;
    }

    public void Receive(ArtistChangedMessage message)
    {
        SelectedMusicProvider!.SelectedArtist = message.artist;
        foreach (var artist in SelectedMusicProvider.TrackedArtists)
            artist.IsActiveArtist = artist == message.artist ? message.artist.IsActiveArtist : false;
    }

    public void Receive(ProviderChangedMessage message)
    {
        SelectedMusicProvider = message.provider;
        foreach (var provider in MusicProviders)
            provider.IsActiveProvider = provider == SelectedMusicProvider;
    }
}
