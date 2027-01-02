using AetherVault.Core;
using AetherVault.Services;
using AetherVault.ViewModels;

namespace AetherVault.Pages;

public partial class SettingsPage : ContentPage
{
    private readonly StatsViewModel _statsViewModel;
    private readonly ICatalogLifecycleService _catalog;
    private readonly IPriceService _prices;
    private readonly IServiceProvider _services;
    private bool _initializingPricePicker;
    private bool _initializingPricePrefSwitches;

    public SettingsPage(StatsViewModel statsViewModel, ICatalogLifecycleService catalog, IPriceService prices, IServiceProvider services)
    {
        InitializeComponent();
        _statsViewModel = statsViewModel;
        _catalog = catalog;
        _prices = prices;
        _services = services;

        _catalog.OnProgress += (msg, pct) =>
        {
            if (DownloadProgress.IsVisible)
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    DownloadProgress.Progress = pct / 100.0;
                    DownloadStatusLabel.Text = msg;
                });
            }
        };

        _catalog.OnDatabaseReady += () =>
        {
            MainThread.BeginInvokeOnMainThread(async () =>
            {
                DbStatusLabel.Text = "Connected";
                DbStatusLabel.TextColor = Palette.LegalGreen;
                DownloadProgress.IsVisible = false;
                DownloadStatusLabel.Text = "Download complete!";
                CancelDownloadBtn.IsVisible = false;
                ForceDbUpdateBtn.IsVisible = true;
                _statsViewModel.InvalidateStats();
                await _statsViewModel.LoadStatsAsync();
            });
        };

        _catalog.OnDatabaseError += _ =>
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                DbStatusLabel.Text = "Download failed";
                DbStatusLabel.TextColor = Palette.BannedRed;
                ForceDbUpdateBtn.IsVisible = true;
                DownloadProgress.IsVisible = false;
                DownloadStatusLabel.Text = "Download failed. Please try again.";
                CancelDownloadBtn.IsVisible = false;
            });
        };

        _catalog.OnDownloadCancelled += () =>
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                DownloadProgress.IsVisible = false;
                CancelDownloadBtn.IsVisible = false;
                ForceDbUpdateBtn.IsVisible = true;
                DownloadStatusLabel.Text = "Download cancelled.";
            });
        };

        _prices.OnPriceSyncProgress += (msg, pct) =>
            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (!PricePreferences.PricesDataEnabled || string.IsNullOrWhiteSpace(msg)) return;
                ShowPriceStatus(pct is > 0 and < 100 ? $"{msg} ({pct}%)" : msg);
            });

        _prices.OnPricesUpdated += () =>
            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (PricePreferences.PricesDataEnabled && PriceStatusLabel.IsVisible)
                    ShowPriceStatus(UserMessages.PricesUpToDate);
            });

        _statsViewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(StatsViewModel.Storage) or nameof(StatsViewModel.CacheStats))
                MainThread.BeginInvokeOnMainThread(UpdateStorageUi);
        };

        InitPriceVendorPicker();
        InitPricePreferenceSwitches();
        UpdatePriceSectionVisibility();
    }

    private void InitPricePreferenceSwitches()
    {
        _initializingPricePrefSwitches = true;
        try
        {
            PricesDataSwitch.IsToggled = PricePreferences.PricesDataEnabled;
            CollectionPriceSwitch.IsToggled = PricePreferences.CollectionPriceDisplayEnabled;
            CollectionPriceSwitch.IsEnabled = PricePreferences.PricesDataEnabled;
        }
        finally
        {
            _initializingPricePrefSwitches = false;
        }
    }

    private void ShowPriceStatus(string message)
    {
        PriceStatusLabel.Text = message;
        PriceStatusLabel.IsVisible = true;
    }

    private void UpdatePriceSectionVisibility()
    {
        bool master = PricePreferences.PricesDataEnabled;
        PriceSourceSection.IsVisible = master;
        CollectionPriceSwitch.IsEnabled = master;
    }

    private void OnPricesDataToggled(object? sender, ToggledEventArgs e) =>
        SafeAsync.Run(() => OnPricesDataToggledAsync(e), "Settings.OnPricesDataToggled");

    private async Task OnPricesDataToggledAsync(ToggledEventArgs e)
    {
        if (_initializingPricePrefSwitches)
            return;

        PricePreferences.PricesDataEnabled = e.Value;
        if (!e.Value)
        {
            _initializingPricePrefSwitches = true;
            try
            {
                PricePreferences.CollectionPriceDisplayEnabled = false;
                CollectionPriceSwitch.IsToggled = false;
            }
            finally
            {
                _initializingPricePrefSwitches = false;
            }
            await _prices.DisablePricesSubsystemAsync();
            ShowPriceStatus(UserMessages.PricesTurnedOff);
        }
        else if (_catalog.IsMtgDatabaseUpdating)
        {
            ShowPriceStatus(UserMessages.PricesWaitingForDatabase);
        }
        else
        {
            ShowPriceStatus(UserMessages.PricesTurnedOn);
            try
            {
                _prices.AllowPriceStartup();
                await _prices.InitializePricesAsync();
            }
            catch (Exception ex)
            {
                Logger.LogStuff($"Enable prices: {ex.Message}", LogLevel.Error);
            }
        }

        UpdatePriceSectionVisibility();
        PricePreferences.NotifyPriceDisplayPreferencesChanged();
        _statsViewModel.InvalidateStats();
        await _statsViewModel.LoadStatsAsync();
        MainThread.BeginInvokeOnMainThread(UpdateStorageUi);
    }

    private void OnCollectionPriceToggled(object? sender, ToggledEventArgs e) =>
        SafeAsync.Run(() => OnCollectionPriceToggledAsync(e), "Settings.OnCollectionPriceToggled");

    private async Task OnCollectionPriceToggledAsync(ToggledEventArgs e)
    {
        if (_initializingPricePrefSwitches)
            return;

        PricePreferences.CollectionPriceDisplayEnabled = e.Value;
        ShowPriceStatus(e.Value ? UserMessages.CollectionPricesShown : UserMessages.CollectionPricesHidden);
        UpdatePriceSectionVisibility();
        PricePreferences.NotifyPriceDisplayPreferencesChanged();
        await _statsViewModel.RefreshTotalValueAsync();
    }

    private static readonly string[] PriceVendorNames = ["TCG Player", "Cardmarket", "Card Kingdom", "ManaPool"];
    private static readonly PriceVendor[] PriceVendorValues = [PriceVendor.TcgPlayer, PriceVendor.Cardmarket, PriceVendor.CardKingdom, PriceVendor.ManaPool];

    private void InitPriceVendorPicker()
    {
        _initializingPricePicker = true;
        try
        {
            PriceVendorPicker.ItemsSource = PriceVendorNames;
            var priority = PriceDisplayHelper.GetVendorPriority();
            var first = priority.Length > 0 ? priority[0] : PriceVendor.TcgPlayer;
            var idx = Array.IndexOf(PriceVendorValues, first);
            PriceVendorPicker.SelectedIndex = idx >= 0 ? idx : 0;
        }
        finally
        {
            _initializingPricePicker = false;
        }
    }

    private void OnPriceVendorPickerChanged(object? sender, EventArgs e) =>
        SafeAsync.Run(() => OnPriceVendorPickerChangedAsync(), "Settings.OnPriceVendorPickerChanged");

    private async Task OnPriceVendorPickerChangedAsync()
    {
        if (_initializingPricePicker || PriceVendorPicker.SelectedIndex < 0 || PriceVendorPicker.SelectedIndex >= PriceVendorValues.Length)
            return;
        PriceDisplayHelper.SetPreferredVendor(PriceVendorValues[PriceVendorPicker.SelectedIndex]);
        await _statsViewModel.RefreshTotalValueAsync();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        SafeAsync.Run(OnAppearingAsync, "Settings.OnAppearing");
    }

    private async Task OnAppearingAsync()
    {

        if (_catalog.DatabaseManager.IsConnected)
        {
            DbStatusLabel.Text = "Connected";
            DbStatusLabel.TextColor = Palette.LegalGreen;
        }
        else if (!AppDataManager.MtgDatabaseExists())
        {
            DbStatusLabel.Text = "Database not downloaded";
            DbStatusLabel.TextColor = Palette.BannedRed;
        }
        else
        {
            DbStatusLabel.Text = "Database exists but not connected";
            DbStatusLabel.TextColor = Palette.RestrictedYellow;
        }

        if (!DownloadProgress.IsVisible)
            ForceDbUpdateBtn.IsVisible = true;

        InitPricePreferenceSwitches();
        UpdatePriceSectionVisibility();

        if (_statsViewModel.IsStatsStale)
            await _statsViewModel.LoadStatsAsync();
        else
            MainThread.BeginInvokeOnMainThread(UpdateStorageUi);
    }

    private void UpdateStorageUi()
    {
        var storage = _statsViewModel.Storage;
        MtgDbSizeLabel.Text = FormatSize(storage.MtgDatabaseSize);
        CollectionDbSizeLabel.Text = FormatSize(storage.CollectionDatabaseSize);
        PricesDbSizeLabel.Text = FormatSize(storage.PricesDatabaseSize);
        ImageCacheSizeLabel.Text = FormatSize(storage.ImageCacheSize);
        TotalStorageSizeLabel.Text = FormatSize(storage.TotalSize);
        CacheStatsLabel.Text = _statsViewModel.CacheStats;
    }

    private static string FormatSize(long bytes) =>
        (bytes / (1024.0 * 1024.0)).ToString("F1") + " MB";

    private void OnDownloadDbClicked(object? sender, EventArgs e) =>
        SafeAsync.Run(OnDownloadDbClickedAsync, "Settings.OnDownloadDbClicked");

    private async Task OnDownloadDbClickedAsync()
    {
        bool confirm = await DisplayAlertAsync(UserMessages.UpdateDatabaseTitle, UserMessages.UpdateDatabaseMessage, "Update", "Not now");
        if (!confirm) return;

        ForceDbUpdateBtn.IsVisible = false;
        DownloadProgress.IsVisible = true;
        DownloadStatusLabel.IsVisible = true;
        CancelDownloadBtn.IsVisible = true;

        _catalog.DownloadDatabase();
    }

    private void OnCancelDownloadClicked(object? sender, EventArgs e) =>
        _catalog.CancelDownload();

    private void OnClearCacheClicked(object? sender, EventArgs e) =>
        SafeAsync.Run(OnClearCacheClickedAsync, "Settings.OnClearCacheClicked");

    private async Task OnClearCacheClickedAsync()
    {
        bool confirm = await DisplayAlertAsync(UserMessages.ClearCacheTitle, UserMessages.ClearCacheMessage, "Yes", "No");
        if (!confirm) return;

        _statsViewModel.ClearCacheCommand.Execute(null);
        await Task.Delay(500);
        CacheStatsLabel.Text = _statsViewModel.CacheStats;
        UpdateStorageUi();
    }

    private void OnExportLogClicked(object? sender, EventArgs e) =>
        SafeAsync.Run(OnExportLogClickedAsync, "Settings.OnExportLogClicked");

    private void OnChooseLegalityFormatsClicked(object? sender, EventArgs e) =>
        SafeAsync.Run(OnChooseLegalityFormatsClickedAsync, "Settings.ChooseFormats");

    private async Task OnChooseLegalityFormatsClickedAsync()
    {
        var page = _services.GetRequiredService<LegalityFormatsPage>();
        await Navigation.PushModalAsync(page);
        var selected = await page.WaitForResultAsync();
        if (selected is null)
            return;

        LegalityDisplayPreferences.SetSelectedFormats(selected);
    }

    private async Task OnExportLogClickedAsync()
    {
        try
        {
            Logger.LogStuff("User requested log export.", LogLevel.Info);
            await Task.Delay(350);

            var source = Logger.GetLogFilePath();
            if (!File.Exists(source))
            {
                await DisplayAlertAsync("Export log", "No log file exists yet. Use the app a bit and try again.", "OK");
                return;
            }

            var dest = Path.Combine(FileSystem.CacheDirectory, $"aethervault_log_{DateTime.UtcNow:yyyyMMdd_HHmmss}.txt");
            File.Copy(source, dest, overwrite: true);

            await Share.Default.RequestAsync(new ShareFileRequest
            {
                Title = "AetherVault log",
                File = new ShareFile(dest)
            });
        }
        catch (Exception ex)
        {
            Logger.LogStuff($"Log export failed: {ex.Message}", LogLevel.Error);
            await DisplayAlertAsync("Export log", $"Could not share the log: {ex.Message}", "OK");
        }
    }
}
